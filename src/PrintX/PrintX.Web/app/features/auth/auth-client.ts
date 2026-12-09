/**
 * Port to the identity provider (design note on #91). Only the adapter behind it talks to
 * Keycloak, so components, the route guard and tests depend on this interface alone.
 * Tokens stay in memory inside the adapter; nothing here writes to web storage.
 */
export type AuthStatus = 'unknown' | 'signedOut' | 'signedIn'

export interface AuthState {
  status: AuthStatus
  /** Display name from the ID token (`name`, falling back to `preferred_username`). */
  name?: string
  /** `sub` claim of the signed-in user. */
  subject?: string
}

export interface AuthClient {
  /** Restores an existing session if there is one. Status leaves `unknown` when it settles. */
  init(): Promise<void>
  readonly state: Readonly<AuthState>
  /** Starts sign-in and returns to `returnPath` (same-origin relative path) afterwards. */
  signIn(returnPath?: string): Promise<void>
  /** Ends the session at the identity provider. */
  signOut(): Promise<void>
  /** A fresh access token, or `undefined` when signed out or the refresh failed. */
  getAccessToken(): Promise<string | undefined>
}
