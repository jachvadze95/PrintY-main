import type {
  AuthorizationChecks,
  AuthorizationRequest,
  IdentityClaims,
  OidcClient,
  OidcTokens,
} from '../utils/oidc-client'
import { OidcError } from '../utils/oidc-client'

export const fakeIssuer = 'https://keycloak.test/realms/printverse'

export interface FakeOidcClientOptions {
  claims?: IdentityClaims
  now?: () => number
  /** Access token lifetime in seconds. */
  accessTokenSeconds?: number
}

/**
 * In-memory `OidcClient` for tests: no network. Each authorization gets its own state, nonce
 * and verifier; a callback must bring back the matching ones. Refresh results can be queued
 * (tokens or errors) and every call is recorded.
 */
export class FakeOidcClient implements OidcClient {
  readonly refreshCalls: string[] = []
  readonly completedCodes: string[] = []
  /** Outcomes for the next refresh calls, in order; when empty, refresh succeeds. */
  readonly refreshOutcomes: (OidcError | 'ok')[] = []
  /** Holds refreshes until released, to test concurrency. */
  refreshGate: Promise<void> | undefined

  private counter = 0
  private readonly claims: IdentityClaims
  private readonly now: () => number
  private readonly accessTokenSeconds: number
  private readonly issued = new Map<string, AuthorizationChecks>()

  constructor(options: FakeOidcClientOptions = {}) {
    this.claims = options.claims ?? { sub: 'user-1', name: 'Ada Lovelace' }
    this.now = options.now ?? Date.now
    this.accessTokenSeconds = options.accessTokenSeconds ?? 300
  }

  async createAuthorization(redirectUri: string): Promise<AuthorizationRequest> {
    const n = ++this.counter
    const checks = { state: `state-${n}`, nonce: `nonce-${n}`, codeVerifier: `verifier-${n}` }
    this.issued.set(checks.state, checks)
    const url = new URL(`${fakeIssuer}/protocol/openid-connect/auth`)
    url.search = new URLSearchParams({
      redirect_uri: redirectUri,
      state: checks.state,
      nonce: checks.nonce,
      code_challenge: `challenge-of-${checks.codeVerifier}`,
      code_challenge_method: 'S256',
    }).toString()
    return { url, ...checks }
  }

  /** The callback URL Keycloak would redirect to, with a code for `state`. */
  callbackUrl(redirectUri: string, state: string, code = `code-${state}`): URL {
    const url = new URL(redirectUri)
    url.searchParams.set('code', code)
    url.searchParams.set('state', state)
    return url
  }

  async completeAuthorization(callbackUrl: URL, expected: AuthorizationChecks) {
    const state = callbackUrl.searchParams.get('state')
    const code = callbackUrl.searchParams.get('code')
    const issued = state ? this.issued.get(state) : undefined
    if (!code || state !== expected.state || !issued) {
      throw new OidcError('rejected', 'The sign-in response failed validation (state).')
    }
    if (issued.nonce !== expected.nonce) {
      throw new OidcError('rejected', 'The sign-in response failed validation (nonce).')
    }
    if (issued.codeVerifier !== expected.codeVerifier) {
      throw new OidcError('rejected', 'Keycloak rejected the sign-in grant (invalid_grant).')
    }
    this.issued.delete(issued.state)
    this.completedCodes.push(code)
    return this.tokens(`signin-${code}`)
  }

  async refresh(refreshToken: string): Promise<OidcTokens> {
    this.refreshCalls.push(refreshToken)
    await this.refreshGate
    const outcome = this.refreshOutcomes.shift() ?? 'ok'
    if (outcome !== 'ok') {
      throw outcome
    }
    return this.tokens(`refresh-${this.refreshCalls.length}`)
  }

  async endSessionUrl(idTokenHint: string | undefined, postLogoutRedirectUri: string) {
    const url = new URL(`${fakeIssuer}/protocol/openid-connect/logout`)
    url.searchParams.set('post_logout_redirect_uri', postLogoutRedirectUri)
    if (idTokenHint) {
      url.searchParams.set('id_token_hint', idTokenHint)
    }
    return url
  }

  tokens(label: string): OidcTokens {
    return {
      accessToken: `access-${label}`,
      accessTokenExpiresAt: this.now() + this.accessTokenSeconds * 1000,
      refreshToken: `refresh-token-${label}`,
      refreshTokenExpiresAt: this.now() + 30 * 60 * 1000,
      idToken: `id-token-${label}`,
      claims: this.claims,
    }
  }
}
