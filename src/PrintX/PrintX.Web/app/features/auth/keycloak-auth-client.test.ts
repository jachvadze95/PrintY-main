// @vitest-environment happy-dom
import type {
  KeycloakInitOptions,
  KeycloakLoginOptions,
  KeycloakLogoutOptions,
  KeycloakTokenParsed,
} from 'keycloak-js'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { KeycloakAuthClient, type KeycloakApi } from './keycloak-auth-client'

const origin = 'http://localhost:5173'

interface StubSession {
  token: string
  claims: KeycloakTokenParsed
}

/** Stand-in for keycloak-js (the external system behind the port). */
class StubKeycloak implements KeycloakApi {
  authenticated = false
  token: string | undefined
  idTokenParsed: KeycloakTokenParsed | undefined
  onTokenExpired: (() => void) | undefined
  onAuthLogout: (() => void) | undefined
  initCalls: KeycloakInitOptions[] = []
  loginCalls: (KeycloakLoginOptions | undefined)[] = []
  logoutCalls: (KeycloakLogoutOptions | undefined)[] = []
  updateTokenCalls: (number | undefined)[] = []
  refreshFails = false

  constructor(
    private readonly session?: StubSession,
    private readonly unreachable = false,
  ) {}

  async init(options: KeycloakInitOptions = {}): Promise<boolean> {
    this.initCalls.push(options)
    if (this.unreachable) {
      throw new Error(`callback ${origin}/#code=secret-code`)
    }
    if (this.session) {
      this.authenticated = true
      this.token = this.session.token
      this.idTokenParsed = this.session.claims
    }
    return this.authenticated
  }

  async login(options?: KeycloakLoginOptions): Promise<void> {
    this.loginCalls.push(options)
  }

  async logout(options?: KeycloakLogoutOptions): Promise<void> {
    this.logoutCalls.push(options)
  }

  async updateToken(minValidity?: number): Promise<boolean> {
    this.updateTokenCalls.push(minValidity)
    if (this.refreshFails) {
      throw new Error('refresh failed')
    }
    this.token = 'token-refreshed'
    return true
  }

  async clearToken(): Promise<void> {
    this.authenticated = false
    this.token = undefined
    this.idTokenParsed = undefined
    this.onAuthLogout?.()
  }
}

const ada: StubSession = {
  token: 'token-1',
  claims: { sub: 'user-1', name: 'Ada Lovelace', preferred_username: 'ada' },
}

afterEach(() => {
  vi.restoreAllMocks()
})

describe('KeycloakAuthClient', () => {
  it('is unknown before the session check', () => {
    const auth = new KeycloakAuthClient(new StubKeycloak(ada), origin)

    expect(auth.state.status).toBe('unknown')
  })

  it('checks the session silently with PKCE S256 and no session iframe', async () => {
    const keycloak = new StubKeycloak()
    const auth = new KeycloakAuthClient(keycloak, origin)

    await auth.init()
    await auth.init()

    expect(keycloak.initCalls).toEqual([
      {
        onLoad: 'check-sso',
        silentCheckSsoRedirectUri: `${origin}/silent-check-sso.html`,
        pkceMethod: 'S256',
        responseMode: 'fragment',
        checkLoginIframe: false,
      },
    ])
  })

  it('is signed out without a session and has no token', async () => {
    const auth = new KeycloakAuthClient(new StubKeycloak(), origin)

    await auth.init()

    expect(auth.state).toEqual({ status: 'signedOut', name: undefined, subject: undefined })
    await expect(auth.getAccessToken()).resolves.toBeUndefined()
  })

  it('is signed in with the name and subject from the ID token', async () => {
    const auth = new KeycloakAuthClient(new StubKeycloak(ada), origin)

    await auth.init()

    expect(auth.state).toEqual({ status: 'signedIn', name: 'Ada Lovelace', subject: 'user-1' })
  })

  it('falls back to preferred_username for the name', async () => {
    const session = { token: 'token-1', claims: { sub: 'user-2', preferred_username: 'grace' } }
    const auth = new KeycloakAuthClient(new StubKeycloak(session), origin)

    await auth.init()

    expect(auth.state.name).toBe('grace')
  })

  it('refreshes the token before handing it out', async () => {
    const keycloak = new StubKeycloak(ada)
    const auth = new KeycloakAuthClient(keycloak, origin)
    await auth.init()

    const token = await auth.getAccessToken()

    expect(keycloak.updateTokenCalls).toEqual([30])
    expect(token).toBe('token-refreshed')
  })

  it('signs out and returns no token when the refresh fails', async () => {
    const keycloak = new StubKeycloak(ada)
    const auth = new KeycloakAuthClient(keycloak, origin)
    await auth.init()
    keycloak.refreshFails = true

    const token = await auth.getAccessToken()

    expect(token).toBeUndefined()
    expect(keycloak.token).toBeUndefined()
    expect(auth.state.status).toBe('signedOut')
  })

  it('signs out when a background refresh after expiry fails', async () => {
    const keycloak = new StubKeycloak(ada)
    const auth = new KeycloakAuthClient(keycloak, origin)
    await auth.init()
    keycloak.refreshFails = true

    keycloak.onTokenExpired?.()
    await vi.waitFor(() => expect(auth.state.status).toBe('signedOut'))

    expect(keycloak.updateTokenCalls).toEqual([30])
  })

  it('is signed out and logs no details when Keycloak cannot be reached', async () => {
    const log = vi.spyOn(console, 'error').mockImplementation(() => {})
    const auth = new KeycloakAuthClient(new StubKeycloak(undefined, true), origin)

    await auth.init()

    expect(auth.state.status).toBe('signedOut')
    expect(log).toHaveBeenCalledWith('[auth] Session check with the identity provider failed.')
  })

  it('signs in back to a same-site return path', async () => {
    const keycloak = new StubKeycloak()
    const auth = new KeycloakAuthClient(keycloak, origin)

    await auth.signIn('/profile?tab=orders')

    expect(keycloak.loginCalls).toEqual([{ redirectUri: `${origin}/profile?tab=orders` }])
  })

  it('signs in back to the home page instead of another site', async () => {
    const keycloak = new StubKeycloak()
    const auth = new KeycloakAuthClient(keycloak, origin)

    await auth.signIn('//evil.example/profile')

    expect(keycloak.loginCalls).toEqual([{ redirectUri: `${origin}/` }])
  })

  it('ends the Keycloak session on sign-out and returns home', async () => {
    const keycloak = new StubKeycloak(ada)
    const auth = new KeycloakAuthClient(keycloak, origin)
    await auth.init()

    await auth.signOut()

    expect(keycloak.logoutCalls).toEqual([{ redirectUri: `${origin}/` }])
  })

  it('writes nothing to web storage or cookies through sign-in, refresh and sign-out', async () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem')
    const setCookie = vi.spyOn(document, 'cookie', 'set')
    const keycloak = new StubKeycloak(ada)
    const auth = new KeycloakAuthClient(keycloak, origin)

    await auth.init()
    await auth.getAccessToken()
    keycloak.onTokenExpired?.()
    await auth.signOut()

    expect(setItem).not.toHaveBeenCalled()
    expect(setCookie).not.toHaveBeenCalled()
  })
})
