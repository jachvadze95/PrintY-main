import Keycloak from 'keycloak-js'
import { reactive, readonly } from 'vue'
import type { AuthClient, AuthState } from './auth-client'
import { safeReturnPath } from './return-path'

/** The part of keycloak-js this adapter uses, so tests can pass a stand-in. */
export type KeycloakApi = Pick<
  Keycloak,
  | 'init'
  | 'login'
  | 'logout'
  | 'updateToken'
  | 'clearToken'
  | 'authenticated'
  | 'token'
  | 'idTokenParsed'
  | 'onTokenExpired'
  | 'onAuthLogout'
>

export interface KeycloakSettings {
  url: string
  realm: string
  clientId: string
}

/** Seconds of validity a token must have left before it is used; otherwise it is refreshed. */
const minValiditySeconds = 30

/**
 * `AuthClient` on keycloak-js: authorization code + PKCE (S256). Tokens live only in the
 * keycloak-js instance in memory; this class never writes them to web storage or cookies.
 */
export class KeycloakAuthClient implements AuthClient {
  private readonly mutableState = reactive<AuthState>({ status: 'unknown' })
  private started: Promise<void> | undefined

  readonly state = readonly(this.mutableState)

  constructor(
    private readonly keycloak: KeycloakApi,
    private readonly origin: string,
  ) {}

  /** Starts once; later calls wait for the same session check. */
  init(): Promise<void> {
    this.started ??= this.start()
    return this.started
  }

  async signIn(returnPath?: string): Promise<void> {
    await this.keycloak.login({ redirectUri: this.origin + safeReturnPath(returnPath) })
  }

  async signOut(): Promise<void> {
    await this.keycloak.logout({ redirectUri: `${this.origin}/` })
  }

  async getAccessToken(): Promise<string | undefined> {
    await this.init()
    if (this.mutableState.status !== 'signedIn') {
      return undefined
    }
    return (await this.refresh()) ? this.keycloak.token : undefined
  }

  private async start(): Promise<void> {
    this.keycloak.onTokenExpired = () => void this.refresh()
    this.keycloak.onAuthLogout = () => this.markSignedOut()
    try {
      await this.keycloak.init({
        onLoad: 'check-sso',
        silentCheckSsoRedirectUri: `${this.origin}/silent-check-sso.html`,
        pkceMethod: 'S256',
        responseMode: 'fragment',
        checkLoginIframe: false,
      })
      this.syncFromKeycloak()
    } catch {
      // The error can describe the callback URL; log only that the check failed.
      console.error('[auth] Session check with the identity provider failed.')
      this.markSignedOut()
    }
  }

  private async refresh(): Promise<boolean> {
    try {
      await this.keycloak.updateToken(minValiditySeconds)
      this.syncFromKeycloak()
      return true
    } catch {
      await this.keycloak.clearToken()
      this.markSignedOut()
      return false
    }
  }

  private syncFromKeycloak(): void {
    const claims = this.keycloak.idTokenParsed
    if (!this.keycloak.authenticated || !claims) {
      this.markSignedOut()
      return
    }
    Object.assign(this.mutableState, {
      status: 'signedIn',
      name: claims.name ?? claims.preferred_username,
      subject: claims.sub,
    })
  }

  private markSignedOut(): void {
    Object.assign(this.mutableState, { status: 'signedOut', name: undefined, subject: undefined })
  }
}

export function createKeycloakAuthClient(settings: KeycloakSettings, origin: string): AuthClient {
  return new KeycloakAuthClient(new Keycloak(settings), origin)
}
