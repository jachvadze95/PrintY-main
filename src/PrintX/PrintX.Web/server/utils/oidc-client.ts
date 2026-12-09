/**
 * Port to the identity provider for the backend for frontend (ADR 0019). Only the adapter
 * behind it (openid-oidc-client.ts) talks to Keycloak; routes and tests depend on this
 * interface, and tests use FakeOidcClient (server/tests).
 */

/** What the browser must bring back to the callback: kept in the sealed transaction cookie. */
export interface AuthorizationChecks {
  state: string
  nonce: string
  codeVerifier: string
}

export interface AuthorizationRequest extends AuthorizationChecks {
  /** Keycloak's authorization endpoint with state, nonce and the S256 PKCE challenge. */
  url: URL
}

/** ID token claims the app uses. Never sent to the browser except through `/auth/session`. */
export interface IdentityClaims {
  sub: string
  name?: string
  preferred_username?: string
  email?: string
}

export interface OidcTokens {
  accessToken: string
  /** Epoch milliseconds. */
  accessTokenExpiresAt: number
  refreshToken?: string
  /** Epoch milliseconds, from Keycloak's `refresh_expires_in` when it sends one. */
  refreshTokenExpiresAt?: number
  idToken?: string
  /** Validated ID token claims; present after sign-in, and after a refresh that returns an ID token. */
  claims?: IdentityClaims
}

export interface OidcClient {
  /** Fresh state, nonce and PKCE (S256) verifier, and the URL to send the browser to. */
  createAuthorization(redirectUri: string): Promise<AuthorizationRequest>
  /**
   * Checks state, exchanges the code with the client secret and the PKCE verifier, and
   * validates the ID token including the nonce. Throws OidcError on any failure.
   */
  completeAuthorization(callbackUrl: URL, expected: AuthorizationChecks): Promise<OidcTokens>
  /** Uses the refresh token once (the realm rotates them). Throws OidcError. */
  refresh(refreshToken: string): Promise<OidcTokens>
  /** Keycloak's end-session URL for RP-initiated logout. */
  endSessionUrl(idTokenHint: string | undefined, postLogoutRedirectUri: string): Promise<URL>
}

/**
 * - `invalid_grant`: the grant is dead (Keycloak session ended, token reused): sign out.
 * - `unavailable`: network error, timeout or 5xx: worth one retry, then 503.
 * - `rejected`: any other refusal or validation failure (state, nonce, signature).
 */
export type OidcErrorKind = 'invalid_grant' | 'unavailable' | 'rejected'

/** The message never contains a token, code or URL, so it is safe to log. */
export class OidcError extends Error {
  constructor(
    readonly kind: OidcErrorKind,
    message: string,
  ) {
    super(message)
    this.name = 'OidcError'
  }
}

/** Display name: `name`, then `preferred_username`, then `email` (#131 O5). */
export function displayName(claims: IdentityClaims | undefined): string | undefined {
  return claims?.name || claims?.preferred_username || claims?.email || undefined
}
