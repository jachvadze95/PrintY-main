/**
 * Port to sign-in (design note on #91, ADR 0019). The adapter behind it talks to the Nuxt BFF;
 * components, the route guard and tests depend on this interface alone. The browser never holds
 * a token: the state below is the whole of what it knows about the user.
 */
export type AuthStatus = 'unknown' | 'signedOut' | 'signedIn'

export interface AuthState {
  status: AuthStatus
  /** Display name of the signed-in user, resolved on the server from the session. */
  name?: string
  /** `sub` claim of the signed-in user. */
  subject?: string
}

export interface AuthClient {
  /** Resolves the session once if the state is still `unknown`. A no-op after that. */
  init(): Promise<void>
  readonly state: Readonly<AuthState>
  /** Starts sign-in and returns to `returnPath` (same-origin relative path) afterwards. */
  signIn(returnPath?: string): Promise<void>
  /** Ends the session here and at the identity provider. */
  signOut(): Promise<void>
  /** The API answered 401: the session is gone. Becomes signed out and starts sign-in. */
  handleUnauthorized(returnPath?: string): Promise<void>
}
