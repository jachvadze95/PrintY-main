import {
  createError,
  defineEventHandler,
  getRequestHeader,
  getRequestIP,
  getRequestWebStream,
  type H3Event,
} from 'h3'
import type { Bff } from './bff'
import { assertSameOriginRequest } from './csrf'
import { clearSessionCookie, readSessionId } from './session-cookies'

/**
 * `/api/**` proxy to PrintX.Api (ADR 0019, decision 6). The browser never holds a token: the
 * proxy attaches the session's access token. Hardening:
 * - the upstream is fixed by server config; the request only supplies a normalised path that
 *   must stay under `/api/`;
 * - request headers are forwarded from an allowlist, so Cookie, Authorization, Host,
 *   Forwarded, X-Forwarded-* and hop-by-hop headers never reach the API; X-Forwarded-Proto
 *   and -Host come from the app origin, X-Forwarded-For from the socket;
 * - response Set-Cookie, CORS and hop-by-hop headers are dropped;
 * - bodies stream both ways, with a time limit and a response size limit.
 */

export const proxyTimeoutMs = 30_000
export const maxResponseBytes = 10 * 1024 * 1024

const forwardedRequestHeaders = [
  'accept',
  'accept-language',
  'content-type',
  'content-length',
  'if-match',
  'if-none-match',
  'if-modified-since',
  'if-unmodified-since',
  'idempotency-key',
  'traceparent',
  'tracestate',
]

const droppedResponseHeaders = new Set([
  'set-cookie',
  'connection',
  'keep-alive',
  'proxy-authenticate',
  'proxy-connection',
  'te',
  'trailer',
  'transfer-encoding',
  'upgrade',
  // fetch has already decoded the body, so the length and encoding no longer apply.
  'content-encoding',
  'content-length',
])

/** The upstream URL for a request path, or undefined when the path leaves `/api/`. */
export function upstreamUrl(apiUrl: string, requestPath: string): URL | undefined {
  const base = new URL(apiUrl)
  const queryAt = requestPath.indexOf('?')
  const path = queryAt < 0 ? requestPath : requestPath.slice(0, queryAt)
  const query = queryAt < 0 ? '' : requestPath.slice(queryAt)
  let decoded: string
  try {
    decoded = decodeURIComponent(path)
  } catch {
    return undefined
  }
  // Encoded slashes, backslashes, dot segments and control characters are refused outright
  // rather than normalised, so the API sees exactly the path the browser asked for.
  if (
    !path.startsWith('/api/') ||
    /%2f|%5c/i.test(path) ||
    decoded.includes('\\') ||
    [...decoded].some((char) => char.charCodeAt(0) < 0x20 || char.charCodeAt(0) === 0x7f) ||
    decoded.split('/').some((segment) => segment === '.' || segment === '..')
  ) {
    return undefined
  }
  const url = new URL(base.origin)
  url.pathname = base.pathname.replace(/\/$/, '') + path
  url.search = query
  if (
    url.origin !== base.origin ||
    !url.pathname.startsWith(`${base.pathname.replace(/\/$/, '')}/api/`)
  ) {
    return undefined
  }
  return url
}

function requestHeaders(event: H3Event, bff: Bff, accessToken: string | undefined): Headers {
  const headers = new Headers()
  for (const name of forwardedRequestHeaders) {
    const value = getRequestHeader(event, name)
    if (value !== undefined) {
      headers.set(name, value)
    }
  }
  const origin = new URL(bff.appOrigin)
  headers.set('x-forwarded-proto', origin.protocol.replace(':', ''))
  headers.set('x-forwarded-host', origin.host)
  const ip = getRequestIP(event) // the socket address only, never a client-sent X-Forwarded-For
  if (ip) {
    headers.set('x-forwarded-for', ip)
  }
  if (accessToken) {
    headers.set('authorization', `Bearer ${accessToken}`)
  }
  return headers
}

function responseHeaders(upstream: Headers): Headers {
  const headers = new Headers()
  upstream.forEach((value, name) => {
    if (!droppedResponseHeaders.has(name) && !name.startsWith('access-control-')) {
      headers.append(name, value)
    }
  })
  return headers
}

/** Passes the body through and errors the stream once it exceeds `limit` bytes. */
function limitSize(body: ReadableStream<Uint8Array>, limit: number) {
  let total = 0
  return body.pipeThrough(
    new TransformStream<Uint8Array, Uint8Array>({
      transform(chunk, controller) {
        total += chunk.byteLength
        if (total > limit) {
          controller.error(new Error('Upstream response too large.'))
          return
        }
        controller.enqueue(chunk)
      },
    }),
  )
}

const problem = (status: number, title: string) =>
  new Response(JSON.stringify({ status, title }), {
    status,
    headers: { 'content-type': 'application/problem+json', 'cache-control': 'no-store' },
  })

export function createApiProxyHandler(getBff: () => Bff) {
  return defineEventHandler(async (event) => {
    const bff = getBff()
    // CSRF first: a cross-site request is refused before any session lookup.
    assertSameOriginRequest(event, bff.appOrigin)

    const target = upstreamUrl(bff.apiUrl, event.path)
    if (!target) {
      throw createError({ statusCode: 400, statusMessage: 'Bad Request' })
    }

    let accessToken: string | undefined
    const sessionId = await readSessionId(event, bff.settings)
    if (sessionId) {
      const result = await bff.tokens.get(sessionId)
      if (result.status === 'unavailable') {
        return problem(503, 'Sign-in service unavailable')
      }
      if (result.status === 'signedOut') {
        // The session ended (expired, or Keycloak refused the refresh).
        clearSessionCookie(event, bff.settings)
        return problem(401, 'Unauthorized')
      }
      accessToken = result.accessToken
    }

    const hasBody = event.method !== 'GET' && event.method !== 'HEAD'
    let upstream: Response
    try {
      // Node's fetch requires `duplex: 'half'` for a streamed request body.
      const init: RequestInit & { duplex?: 'half' } = {
        method: event.method,
        headers: requestHeaders(event, bff, accessToken),
        body: hasBody ? getRequestWebStream(event) : undefined,
        duplex: hasBody ? 'half' : undefined,
        redirect: 'manual',
        signal: AbortSignal.timeout(proxyTimeoutMs),
      }
      upstream = await bff.fetch(target, init)
    } catch {
      bff.log('API proxy: upstream unreachable or timed out.')
      return problem(502, 'Bad Gateway')
    }

    const length = Number(upstream.headers.get('content-length') ?? 0)
    if (length > maxResponseBytes) {
      await upstream.body?.cancel()
      return problem(502, 'Bad Gateway')
    }
    const body = upstream.body ? limitSize(upstream.body, maxResponseBytes) : null
    return new Response(body, {
      status: upstream.status,
      statusText: upstream.statusText,
      headers: responseHeaders(upstream.headers),
    })
  })
}
