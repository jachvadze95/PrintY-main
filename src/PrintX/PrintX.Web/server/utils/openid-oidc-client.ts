import * as oidc from 'openid-client'
import {
  type AuthorizationChecks,
  type IdentityClaims,
  type OidcClient,
  OidcError,
  type OidcTokens,
} from './oidc-client'

export interface OpenidOidcClientOptions {
  /** Realm URL, e.g. `http://localhost:18080/realms/printverse`. https, or http on loopback only. */
  issuer: string
  clientId: string
  /** Confidential client secret; server-only config, never logged. */
  clientSecret: string
  /** Replaces fetch for every request to Keycloak, for tests. */
  fetch?: typeof globalThis.fetch
  now?: () => number
}

const scope = 'openid profile email'

/** The `OidcClient` adapter on openid-client (ADR 0019): discovery, PKCE S256, nonce, refresh. */
export function createOpenidOidcClient(options: OpenidOidcClientOptions): OidcClient {
  const now = options.now ?? Date.now
  let configuration: Promise<oidc.Configuration> | undefined

  // Discovery runs once, on first use, and again after a failure.
  function config(): Promise<oidc.Configuration> {
    configuration ??= discover().catch((error: unknown) => {
      configuration = undefined
      throw toOidcError(error, 'discovery')
    })
    return configuration
  }

  async function discover(): Promise<oidc.Configuration> {
    const issuer = new URL(options.issuer)
    const loopback = issuer.protocol === 'http:' && isLoopback(issuer.hostname)
    if (issuer.protocol !== 'https:' && !loopback) {
      throw new OidcError('rejected', 'The OIDC issuer must use https (http only on localhost).')
    }
    const discoveryOptions: oidc.DiscoveryRequestOptions = {
      execute: loopback ? [oidc.allowInsecureRequests] : [],
    }
    const fetch = options.fetch
    if (fetch) {
      // Also used for every later request made with the discovered configuration.
      discoveryOptions[oidc.customFetch] = (url, init) => fetch(url, init as RequestInit)
    }
    return oidc.discovery(
      issuer,
      options.clientId,
      options.clientSecret,
      undefined,
      discoveryOptions,
    )
  }

  function toTokens(response: oidc.TokenEndpointResponse & oidc.TokenEndpointResponseHelpers) {
    const issuedAt = now()
    const refreshExpiresIn = response.refresh_expires_in
    const claims = response.claims()
    const tokens: OidcTokens = {
      accessToken: response.access_token,
      // The raw expires_in on the injected clock; openid-client's expiresIn() reads the real
      // clock. No expires_in: treat the token as due for refresh on next use.
      accessTokenExpiresAt: issuedAt + (response.expires_in ?? 0) * 1000,
      refreshToken: response.refresh_token,
      refreshTokenExpiresAt:
        typeof refreshExpiresIn === 'number' && refreshExpiresIn > 0
          ? issuedAt + refreshExpiresIn * 1000
          : undefined,
      idToken: response.id_token,
      claims: claims ? pickClaims(claims) : undefined,
    }
    return tokens
  }

  return {
    async createAuthorization(redirectUri) {
      const configuration = await config()
      const codeVerifier = oidc.randomPKCECodeVerifier()
      const state = oidc.randomState()
      const nonce = oidc.randomNonce()
      const url = oidc.buildAuthorizationUrl(configuration, {
        redirect_uri: redirectUri,
        scope,
        code_challenge: await oidc.calculatePKCECodeChallenge(codeVerifier),
        code_challenge_method: 'S256',
        state,
        nonce,
      })
      return { url, state, nonce, codeVerifier }
    },

    async completeAuthorization(callbackUrl, expected: AuthorizationChecks) {
      const configuration = await config()
      try {
        const response = await oidc.authorizationCodeGrant(configuration, callbackUrl, {
          expectedState: expected.state,
          expectedNonce: expected.nonce,
          pkceCodeVerifier: expected.codeVerifier,
          idTokenExpected: true,
        })
        return toTokens(response)
      } catch (error) {
        throw toOidcError(error, 'sign-in')
      }
    },

    async refresh(refreshToken) {
      const configuration = await config()
      try {
        return toTokens(await oidc.refreshTokenGrant(configuration, refreshToken))
      } catch (error) {
        throw toOidcError(error, 'refresh')
      }
    },

    async endSessionUrl(idTokenHint, postLogoutRedirectUri) {
      const configuration = await config()
      return oidc.buildEndSessionUrl(configuration, {
        client_id: options.clientId,
        post_logout_redirect_uri: postLogoutRedirectUri,
        ...(idTokenHint ? { id_token_hint: idTokenHint } : {}),
      })
    },
  }
}

/**
 * The ID token signature is not checked: it comes straight from the token endpoint, and OIDC
 * Core §3.1.3.7 (step 6) lets TLS server validation stand in for it. That only holds when:
 * - the issuer is https, or loopback http, where traffic never leaves the host (enforced above);
 * - Node's TLS verification stays on: never set NODE_TLS_REJECT_UNAUTHORIZED=0;
 * - the server reaches Keycloak at its public https issuer URL. An internal
 *   `http://keycloak:8080` is refused here and would also fail the `iss` check.
 */
function isLoopback(hostname: string): boolean {
  return hostname === 'localhost' || hostname === '127.0.0.1' || hostname === '[::1]'
}

function pickClaims(claims: oidc.IDToken): IdentityClaims {
  const text = (value: unknown) => (typeof value === 'string' ? value : undefined)
  return {
    sub: claims.sub,
    name: text(claims.name),
    preferred_username: text(claims.preferred_username),
    email: text(claims.email),
  }
}

/** Maps any failure to an OidcError whose message holds no token, code or URL. */
export function toOidcError(error: unknown, step: string): OidcError {
  if (error instanceof OidcError) {
    return error
  }
  if (error instanceof oidc.ResponseBodyError) {
    if (error.error === 'invalid_grant') {
      return new OidcError('invalid_grant', `Keycloak rejected the ${step} grant (invalid_grant).`)
    }
    const kind = error.status >= 500 ? 'unavailable' : 'rejected'
    return new OidcError(
      kind,
      `Keycloak answered the ${step} with ${error.error} (${error.status}).`,
    )
  }
  const status = error instanceof Error && error.cause instanceof Response ? error.cause.status : 0
  if (status >= 500) {
    return new OidcError('unavailable', `Keycloak answered the ${step} with HTTP ${status}.`)
  }
  if (isNetworkError(error)) {
    return new OidcError('unavailable', `Keycloak could not be reached for the ${step}.`)
  }
  const code = error instanceof oidc.ClientError && error.code ? ` (${error.code})` : ''
  return new OidcError('rejected', `The ${step} response failed validation${code}.`)
}

// fetch rejects with a plain TypeError ("fetch failed") when the network fails; argument
// errors from openid-client are coded (ERR_*) TypeErrors and are not retried.
function isNetworkError(error: unknown): boolean {
  const fetchFailure = (value: unknown) =>
    value instanceof TypeError && !('code' in value && String(value.code).startsWith('ERR_'))
  return (
    fetchFailure(error) ||
    (error instanceof DOMException &&
      (error.name === 'TimeoutError' || error.name === 'AbortError')) ||
    (error instanceof Error && fetchFailure(error.cause))
  )
}
