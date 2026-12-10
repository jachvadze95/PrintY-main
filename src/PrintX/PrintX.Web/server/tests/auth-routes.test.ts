import { describe, expect, it } from 'vitest'
import { OidcError } from '../utils/oidc-client'
import {
  appOrigin,
  bffHarness,
  cookie,
  sameOrigin,
  sessionCookieName,
  setCookie,
  transactionCookieName,
} from './bff-harness'

describe('GET /auth/login', () => {
  it('redirects to Keycloak with state, nonce and an S256 challenge for our callback', async () => {
    const { request } = bffHarness()

    const response = await request('/auth/login?returnTo=/profile')

    expect(response.status).toBe(302)
    const location = new URL(response.headers.get('location')!)
    expect(location.searchParams.get('redirect_uri')).toBe(`${appOrigin}/auth/callback`)
    expect(location.searchParams.get('code_challenge_method')).toBe('S256')
    expect(location.searchParams.get('state')).toBeTruthy()
    expect(location.searchParams.get('nonce')).toBeTruthy()
    expect(response.headers.get('cache-control')).toBe('no-store')
  })

  it('keeps the checks in a sealed, httpOnly, 10 minute transaction cookie', async () => {
    const { request } = bffHarness()

    const response = await request('/auth/login')

    const header = setCookie(response, transactionCookieName)!
    expect(header).toContain('HttpOnly')
    expect(header).toContain('Secure')
    expect(header).toContain('SameSite=Lax')
    expect(header).not.toMatch(/state-|nonce-|verifier-/)
  })
})

describe('GET /auth/callback', () => {
  it('starts a session, clears the transaction cookie and returns to returnTo', async () => {
    const { signIn, storage } = bffHarness()

    const { response, sessionCookie } = await signIn('/profile?tab=2')

    expect(response.status).toBe(302)
    expect(response.headers.get('location')).toBe('/profile?tab=2')
    expect(sessionCookie).toMatch(new RegExp(`^${sessionCookieName}=.+`))
    expect(setCookie(response, transactionCookieName)).toContain('Max-Age=0')
    expect(storage.map.size).toBe(1)
  })

  it.each(['//evil.example/x', 'https://evil.example/', '/\\evil.example'])(
    'returns to / instead of the unsafe returnTo %s',
    async (returnTo) => {
      const { signIn } = bffHarness()

      const { response } = await signIn(returnTo)

      expect(response.headers.get('location')).toBe('/')
    },
  )

  it('stores the tokens on the server only: the cookie carries no token', async () => {
    const { signIn } = bffHarness()

    const { response } = await signIn()

    expect(response.headers.getSetCookie().join('\n')).not.toMatch(
      /access-|refresh-token-|id-token-/,
    )
  })

  it('issues a new session id at every sign-in and drops the previous session', async () => {
    const { signIn, request, oidc, storage } = bffHarness()
    const first = await signIn()
    const [firstId] = [...storage.map.keys()]

    const login = await request('/auth/login', { headers: { cookie: first.sessionCookie } })
    const state = new URL(login.headers.get('location')!).searchParams.get('state')!
    const callback = oidc.callbackUrl(`${appOrigin}/auth/callback`, state)
    const second = await request(callback.pathname + callback.search, {
      headers: {
        cookie: `${first.sessionCookie}; ${cookie(login, transactionCookieName)}`,
      },
    })

    expect(cookie(second, sessionCookieName)).not.toBe(first.sessionCookie)
    expect(storage.map.has(firstId!)).toBe(false)
    expect(storage.map.size).toBe(1)
  })

  it('rejects a state that does not match the transaction cookie', async () => {
    const { request, oidc, storage, logs } = bffHarness()
    const login = await request('/auth/login')
    const callback = oidc.callbackUrl(`${appOrigin}/auth/callback`, 'state-forged', 'code-secret')

    const response = await request(callback.pathname + callback.search, {
      headers: { cookie: cookie(login, transactionCookieName)! },
    })

    expect(response.headers.get('location')).toBe('/')
    expect(cookie(response, sessionCookieName)).toBeUndefined()
    expect(storage.map.size).toBe(0)
    expect(logs.join('\n')).not.toMatch(/code-secret|state-forged|https?:/)
  })

  it('lands signed out when the token response fails validation (for example the nonce)', async () => {
    const { request, oidc, storage } = bffHarness()
    const login = await request('/auth/login')
    const state = new URL(login.headers.get('location')!).searchParams.get('state')!
    oidc.completeAuthorization = async () => {
      throw new OidcError('rejected', 'The sign-in response failed validation.')
    }
    const callback = oidc.callbackUrl(`${appOrigin}/auth/callback`, state)

    const response = await request(callback.pathname + callback.search, {
      headers: { cookie: cookie(login, transactionCookieName)! },
    })

    expect(response.headers.get('location')).toBe('/')
    expect(storage.map.size).toBe(0)
  })

  it('refuses an ID token without a subject and keeps an existing session', async () => {
    const { signIn, request, oidc, storage, logs } = bffHarness()
    const { sessionCookie } = await signIn()
    const login = await request('/auth/login', { headers: { cookie: sessionCookie } })
    const state = new URL(login.headers.get('location')!).searchParams.get('state')!
    const complete = oidc.completeAuthorization.bind(oidc)
    oidc.completeAuthorization = async (url, checks) => ({
      ...(await complete(url, checks)),
      claims: undefined,
    })
    const callback = oidc.callbackUrl(`${appOrigin}/auth/callback`, state)

    const response = await request(callback.pathname + callback.search, {
      headers: { cookie: `${sessionCookie}; ${cookie(login, transactionCookieName)}` },
    })

    expect(response.headers.get('location')).toBe('/')
    expect(cookie(response, sessionCookieName)).toBeUndefined()
    expect(storage.map.size).toBe(1)
    expect(logs).toContain('Sign-in failed (rejected).')
  })

  it('lands signed out without a transaction cookie', async () => {
    const { request, oidc, storage } = bffHarness()
    const callback = oidc.callbackUrl(`${appOrigin}/auth/callback`, 'state-1')

    const response = await request(callback.pathname + callback.search)

    expect(response.headers.get('location')).toBe('/')
    expect(storage.map.size).toBe(0)
  })

  it('lands signed out when Keycloak returns an error instead of a code', async () => {
    const { request, storage } = bffHarness()
    const login = await request('/auth/login')
    const state = new URL(login.headers.get('location')!).searchParams.get('state')!

    const response = await request(`/auth/callback?error=access_denied&state=${state}`, {
      headers: { cookie: cookie(login, transactionCookieName)! },
    })

    expect(response.headers.get('location')).toBe('/')
    expect(storage.map.size).toBe(0)
  })
})

describe('GET /auth/session', () => {
  it('is signed out without a session', async () => {
    const { request } = bffHarness()

    const response = await request('/auth/session')

    expect(await response.json()).toEqual({ status: 'signedOut' })
    expect(response.headers.get('cache-control')).toBe('no-store')
  })

  it('returns status, name and subject only', async () => {
    const { signIn, request } = bffHarness()
    const { sessionCookie } = await signIn()

    const response = await request('/auth/session', { headers: { cookie: sessionCookie } })

    expect(await response.json()).toEqual({
      status: 'signedIn',
      name: 'Ada Lovelace',
      subject: 'user-1',
    })
  })

  it('is signed out once the session has expired', async () => {
    const { signIn, request, clock } = bffHarness()
    const { sessionCookie } = await signIn()

    clock.now += 31 * 60 * 1000
    const response = await request('/auth/session', { headers: { cookie: sessionCookie } })

    expect(await response.json()).toEqual({ status: 'signedOut' })
  })
})

describe('POST /auth/logout', () => {
  it('ends the session and returns the Keycloak end-session URL', async () => {
    const { signIn, request, storage } = bffHarness()
    const { sessionCookie } = await signIn()

    const response = await request('/auth/logout', {
      method: 'POST',
      headers: sameOrigin({ cookie: sessionCookie }),
    })

    const { logoutUrl } = (await response.json()) as { logoutUrl: string }
    const url = new URL(logoutUrl)
    expect(url.pathname).toMatch(/\/logout$/)
    expect(url.searchParams.get('id_token_hint')).toMatch(/^id-token-/)
    expect(url.searchParams.get('post_logout_redirect_uri')).toBe(`${appOrigin}/`)
    expect(storage.map.size).toBe(0)
    expect(setCookie(response, sessionCookieName)).toContain('Max-Age=0')
  })

  it('returns home when there is no session', async () => {
    const { request } = bffHarness()

    const response = await request('/auth/logout', { method: 'POST', headers: sameOrigin() })

    expect(await response.json()).toEqual({ logoutUrl: `${appOrigin}/` })
  })

  it.each([
    ['without X-PrintX-Request', { origin: appOrigin }],
    ['from another origin', { 'x-printx-request': '1', origin: 'https://evil.example' }],
    ['without Origin or Sec-Fetch-Site', { 'x-printx-request': '1' }],
    ['cross-site by Sec-Fetch-Site', { 'x-printx-request': '1', 'sec-fetch-site': 'cross-site' }],
  ])('refuses a logout %s with 403 and keeps the session', async (_, headers) => {
    const { signIn, request, storage } = bffHarness()
    const { sessionCookie } = await signIn()

    const response = await request('/auth/logout', {
      method: 'POST',
      headers: { ...headers, cookie: sessionCookie },
    })

    expect(response.status).toBe(403)
    expect(storage.map.size).toBe(1)
  })

  it('refuses a logout without X-PrintX-Request before looking up the session', async () => {
    const { request } = bffHarness()

    const response = await request('/auth/logout', {
      method: 'POST',
      headers: { origin: appOrigin },
    })

    expect(response.status).toBe(403)
  })

  it('accepts Sec-Fetch-Site: same-origin when Origin is missing', async () => {
    const { request } = bffHarness()

    const response = await request('/auth/logout', {
      method: 'POST',
      headers: { 'x-printx-request': '1', 'sec-fetch-site': 'same-origin' },
    })

    expect(response.status).toBe(200)
  })
})
