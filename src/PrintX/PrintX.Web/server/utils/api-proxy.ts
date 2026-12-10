import {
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
 * - response Set-Cookie, CORS and hop-by-hop headers are dropped, and an absolute Location
 *   on the upstream origin becomes a path, so the internal host never reaches the browser;
 * - bodies stream both ways, with a time limit and a response size limit. A response that
 *   fails mid-stream destroys the connection, and a client that disconnects aborts the
 *   upstream call.
 *
 * A request with a session cookie whose session is gone (expired, refused refresh, or a
 * restart of the in-memory store) gets 401 and a cleared cookie, not an anonymous forward:
 * the 401 tells the browser it is signed out (see README).
 */

export const proxyTimeoutMs = 30_000
export const maxResponseBytes = 10 * 1024 * 1024

export interface ApiProxyOptions {
  /** Total time for the upstream call, body included. */
  timeoutMs?: number
  /** Largest response body passed to the browser. */
  maxResponseBytes?: number
}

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

/**
 * A `Location` or `Content-Location` for the browser: relative values stay as they are; an
 * absolute URL on the upstream origin becomes its path (outside the upstream base path it is
 * dropped); other origins (for example Keycloak) stay.
 */
export function browserLocation(value: string, apiUrl: string): string | undefined {
  let url: URL
  try {
    url = new URL(value)
  } catch {
    return value // relative
  }
  const base = new URL(apiUrl)
  if (url.origin !== base.origin) {
    return value
  }
  const prefix = base.pathname.replace(/\/$/, '')
  if (!url.pathname.startsWith(`${prefix}/`)) {
    return undefined
  }
  return url.pathname.slice(prefix.length) + url.search + url.hash
}

function responseHeaders(upstream: Headers, apiUrl: string): Headers {
  const headers = new Headers()
  upstream.forEach((value, name) => {
    if (droppedResponseHeaders.has(name) || name.startsWith('access-control-')) {
      return
    }
    if (name === 'location' || name === 'content-location') {
      const location = browserLocation(value, apiUrl)
      if (location !== undefined) {
        headers.set(name, location)
      }
      return
    }
    headers.append(name, value)
  })
  return headers
}

/**
 * Passes the upstream body through. When it fails (size limit, upstream error, timeout or
 * abort), `onFail` runs before the stream errors, so the caller can end the connection
 * instead of leaving the browser waiting on a half-sent response.
 */
function guardBody(body: ReadableStream<Uint8Array>, limit: number, onFail: () => void) {
  const reader = body.getReader()
  let total = 0
  return new ReadableStream<Uint8Array>({
    async pull(controller) {
      try {
        const { done, value } = await reader.read()
        if (done) {
          controller.close()
          return
        }
        total += value.byteLength
        if (total > limit) {
          throw new Error('Upstream response too large.')
        }
        controller.enqueue(value)
      } catch (error) {
        reader.cancel().catch(() => {})
        onFail()
        controller.error(error)
      }
    },
    cancel(reason) {
      return reader.cancel(reason)
    },
  })
}

/** Ends the browser connection abruptly, so a failed body is never mistaken for a full one. */
function destroyResponse(event: H3Event) {
  const res = event.node?.res as { destroy?: () => void } | undefined
  if (typeof res?.destroy === 'function') {
    res.destroy()
  }
}

/** Aborts `controller` when the browser goes away before the response has finished. */
function abortOnClientClose(event: H3Event, controller: AbortController) {
  const res = event.node?.res as
    { on?: (name: 'close', listener: () => void) => void; writableFinished?: boolean } | undefined
  if (typeof res?.on !== 'function') {
    return
  }
  res.on('close', () => {
    if (!res.writableFinished) {
      controller.abort(new Error('Client disconnected.'))
    }
  })
}

const problem = (status: number, title: string) =>
  new Response(JSON.stringify({ status, title }), {
    status,
    headers: { 'content-type': 'application/problem+json', 'cache-control': 'no-store' },
  })

export function createApiProxyHandler(getBff: () => Bff, options: ApiProxyOptions = {}) {
  const timeoutMs = options.timeoutMs ?? proxyTimeoutMs
  const sizeLimit = options.maxResponseBytes ?? maxResponseBytes
  return defineEventHandler(async (event) => {
    const bff = getBff()
    // CSRF first: a cross-site request is refused before any session lookup.
    assertSameOriginRequest(event, bff.appOrigin)

    const target = upstreamUrl(bff.apiUrl, event.path)
    if (!target) {
      return problem(400, 'Bad Request') // never echoes the refused path
    }

    let accessToken: string | undefined
    const sessionId = await readSessionId(event, bff.settings)
    if (sessionId) {
      const result = await bff.tokens.get(sessionId)
      if (result.status === 'unavailable') {
        return problem(503, 'Sign-in service unavailable')
      }
      if (result.status === 'signedOut') {
        // The session ended (expired, refused refresh, or lost in a restart): 401, not an
        // anonymous forward, so the browser learns it is signed out.
        clearSessionCookie(event, bff.settings)
        return problem(401, 'Unauthorized')
      }
      accessToken = result.accessToken
    }

    const hasBody = event.method !== 'GET' && event.method !== 'HEAD'
    const clientGone = new AbortController()
    abortOnClientClose(event, clientGone)
    const signal = AbortSignal.any([clientGone.signal, AbortSignal.timeout(timeoutMs)])
    let upstream: Response
    try {
      // Node's fetch requires `duplex: 'half'` for a streamed request body.
      const init: RequestInit & { duplex?: 'half' } = {
        method: event.method,
        headers: requestHeaders(event, bff, accessToken),
        body: hasBody ? getRequestWebStream(event) : undefined,
        duplex: hasBody ? 'half' : undefined,
        redirect: 'manual',
        signal,
      }
      upstream = await bff.fetch(target, init)
    } catch (error) {
      if (error instanceof DOMException && error.name === 'TimeoutError') {
        bff.log('API proxy: upstream timed out.')
        return problem(504, 'Gateway Timeout')
      }
      bff.log('API proxy: upstream unreachable.')
      return problem(502, 'Bad Gateway')
    }

    const length = Number(upstream.headers.get('content-length') ?? 0)
    if (length > sizeLimit) {
      await upstream.body?.cancel()
      return problem(502, 'Bad Gateway')
    }
    const body = upstream.body
      ? guardBody(upstream.body, sizeLimit, () => {
          bff.log('API proxy: response stopped (size limit, upstream error or timeout).')
          clientGone.abort()
          destroyResponse(event)
        })
      : null
    return new Response(body, {
      status: upstream.status,
      statusText: upstream.statusText,
      headers: responseHeaders(upstream.headers, bff.apiUrl),
    })
  })
}
