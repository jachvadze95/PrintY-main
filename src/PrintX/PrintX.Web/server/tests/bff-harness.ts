import { createApp, createRouter, toWebHandler } from 'h3'
import { type ApiProxyOptions, createApiProxyHandler } from '../utils/api-proxy'
import {
  createCallbackHandler,
  createLoginHandler,
  createLogoutHandler,
  createSessionHandler,
} from '../utils/auth-handlers'
import type { Bff } from '../utils/bff'
import { resolveSessionSettings } from '../utils/session-cookies'
import { createSessionStore } from '../utils/session-store'
import { createAccessTokenSource } from '../utils/token-refresh'
import { FakeOidcClient } from './fake-oidc-client'
import { memoryStorage } from './memory-storage'

export const appOrigin = 'https://printx.example'
export const apiUrl = 'http://printx-api.internal:5280'
export const sessionCookieName = '__Host-Http-printx_session'
export const transactionCookieName = '__Host-Http-printx_signin'

export interface UpstreamCall {
  url: string
  method: string
  headers: Headers
  body: string
  redirect: RequestRedirect
  signal: AbortSignal
}

/**
 * The BFF routes on fakes: FakeOidcClient, an in-memory store and a recording upstream. The
 * upstream sees the proxy's abort signal and redirect mode, like a real fetch would.
 */
export function bffHarness(
  upstream?: (request: Request) => Response | Promise<Response>,
  proxyOptions?: ApiProxyOptions,
) {
  const clock = { now: Date.now() }
  const now = () => clock.now
  const oidc = new FakeOidcClient({ now })
  const storage = memoryStorage()
  const store = createSessionStore(storage, now)
  const logs: string[] = []
  const log = (line: string) => logs.push(line)
  const calls: UpstreamCall[] = []
  const fetch = (async (input: string | URL | Request, init?: RequestInit) => {
    const request = new Request(input, init)
    calls.push({
      url: request.url,
      method: request.method,
      headers: request.headers,
      body: request.body ? await request.text() : '',
      redirect: request.redirect,
      signal: request.signal,
    })
    return upstream
      ? upstream(
          new Request(request.url, {
            method: request.method,
            headers: request.headers,
            redirect: request.redirect,
            signal: request.signal,
          }),
        )
      : Response.json({ ok: true })
  }) as typeof globalThis.fetch
  const bff: Bff = {
    appOrigin,
    apiUrl,
    settings: resolveSessionSettings({
      secret: 'a-test-only-seal-password-of-40-chars!!!',
      appOrigin,
    }),
    store,
    oidc,
    tokens: createAccessTokenSource({ store, oidc, now, log }),
    fetch,
    log,
    now,
  }
  const getBff = () => bff

  const router = createRouter()
  router.get('/auth/login', createLoginHandler(getBff))
  router.get('/auth/callback', createCallbackHandler(getBff))
  router.get('/auth/session', createSessionHandler(getBff))
  router.post('/auth/logout', createLogoutHandler(getBff))
  router.use('/api/**', createApiProxyHandler(getBff, proxyOptions))
  const app = createApp()
  app.use(router)
  const handler = toWebHandler(app)

  const request = (path: string, init: RequestInit = {}) =>
    handler(new Request(new URL(path, appOrigin), init))

  /** Runs login and callback; returns the session cookie (`name=value`) and the response. */
  async function signIn(returnTo = '/profile') {
    const login = await request(`/auth/login?returnTo=${encodeURIComponent(returnTo)}`)
    const transaction = cookie(login, transactionCookieName)!
    const state = new URL(login.headers.get('location')!).searchParams.get('state')!
    const callback = oidc.callbackUrl(`${appOrigin}/auth/callback`, state)
    const response = await request(callback.pathname + callback.search, {
      headers: { cookie: transaction },
    })
    return { response, sessionCookie: cookie(response, sessionCookieName)! }
  }

  return { app, bff, oidc, store, storage, logs, calls, clock, request, signIn }
}

/** `name=value` of the named Set-Cookie on a response, or undefined. */
export function cookie(response: Response, name: string): string | undefined {
  const header = response.headers.getSetCookie().find((value) => value.startsWith(`${name}=`))
  return header?.split(';')[0]
}

/** The full Set-Cookie header for `name`, with attributes. */
export function setCookie(response: Response, name: string): string | undefined {
  return response.headers.getSetCookie().find((value) => value.startsWith(`${name}=`))
}

/** Headers of a same-origin request from the app's own client. */
export const sameOrigin = (extra: Record<string, string> = {}) => ({
  'x-printx-request': '1',
  origin: appOrigin,
  ...extra,
})
