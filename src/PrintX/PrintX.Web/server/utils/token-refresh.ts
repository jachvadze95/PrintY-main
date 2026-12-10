import { type OidcClient, OidcError } from './oidc-client'
import type { SessionStore, StoredSession } from './session-store'

/** Refresh when this little of the access token's life is left (ADR 0019, decision 5). */
export const refreshSkewMs = 30_000

/**
 * - `ok`: a usable access token.
 * - `signedOut`: no session, or Keycloak ended it (invalid_grant): the caller answers 401.
 * - `unavailable`: Keycloak failed twice (network or 5xx): the caller answers 503; the
 *   session is kept so the next request can try again.
 */
export type AccessTokenResult =
  | { status: 'ok'; accessToken: string; session: StoredSession }
  | { status: 'signedOut' }
  | { status: 'unavailable' }

export interface AccessTokenSource {
  get(sessionId: string): Promise<AccessTokenResult>
}

export interface AccessTokenSourceOptions {
  store: SessionStore
  oidc: OidcClient
  now?: () => number
  /** Logs one line per failed refresh; the message never holds a token. */
  log?: (message: string) => void
}

/**
 * Returns a usable access token for a session, refreshing it first when it is about to
 * expire. The realm rotates refresh tokens with zero reuse, so concurrent requests of one
 * session must share a single refresh: the in-flight promise is kept per session id.
 *
 * This lock is in-process only. It is enough for the one Nuxt instance of ADR 0009; with a
 * shared session store and several instances, the refresh also needs a lock across
 * instances (for example in the shared store), or two instances race the rotation and one of
 * them signs the user out.
 */
export function createAccessTokenSource(options: AccessTokenSourceOptions): AccessTokenSource {
  const { store, oidc } = options
  const now = options.now ?? Date.now
  const log = options.log ?? (() => {})
  const inFlight = new Map<string, Promise<AccessTokenResult>>()

  /**
   * Runs inside the single flight. It reads the session again rather than trusting the read
   * that started the flight: with a slow storage driver, that read can finish after another
   * request's whole refresh, and its refresh token is then already rotated and used, so
   * sending it would make the realm answer invalid_grant and sign the user out.
   */
  async function refresh(sessionId: string): Promise<AccessTokenResult> {
    const session = await store.get(sessionId)
    if (!session) {
      return { status: 'signedOut' }
    }
    if (session.tokens.accessTokenExpiresAt - now() > refreshSkewMs) {
      return { status: 'ok', accessToken: session.tokens.accessToken, session }
    }
    const refreshToken = session.tokens.refreshToken
    if (!refreshToken) {
      await store.delete(sessionId)
      return { status: 'signedOut' }
    }
    for (let attempt = 1; ; attempt++) {
      try {
        const tokens = await oidc.refresh(refreshToken)
        // OIDC Core §12.2: a refreshed ID token must name the same user as the session.
        if (tokens.claims && tokens.claims.sub !== session.subject) {
          throw new OidcError('rejected', 'The refreshed ID token names another subject.')
        }
        const updated = await store.updateTokens(sessionId, tokens)
        return updated
          ? { status: 'ok', accessToken: updated.tokens.accessToken, session: updated }
          : { status: 'signedOut' }
      } catch (error) {
        // `error`: not an answer from Keycloak (for example a storage failure after the
        // rotation). The old refresh token may already be used, so it signs out like a refusal.
        const kind = error instanceof OidcError ? error.kind : 'error'
        log(`Token refresh failed (${kind}, attempt ${attempt}).`)
        if (kind === 'unavailable' && attempt < 2) {
          continue
        }
        if (kind === 'unavailable') {
          return { status: 'unavailable' }
        }
        // invalid_grant, or any other refusal: the session cannot be renewed.
        await store.delete(sessionId)
        return { status: 'signedOut' }
      }
    }
  }

  return {
    async get(sessionId) {
      const running = inFlight.get(sessionId)
      if (running) {
        return running
      }
      const session = await store.get(sessionId)
      if (!session) {
        return { status: 'signedOut' }
      }
      if (session.tokens.accessTokenExpiresAt - now() > refreshSkewMs) {
        return { status: 'ok', accessToken: session.tokens.accessToken, session }
      }
      // Another request may have started the refresh while this one read the store.
      const again = inFlight.get(sessionId)
      if (again) {
        return again
      }
      const promise = refresh(sessionId).finally(() => inFlight.delete(sessionId))
      inFlight.set(sessionId, promise)
      return promise
    },
  }
}
