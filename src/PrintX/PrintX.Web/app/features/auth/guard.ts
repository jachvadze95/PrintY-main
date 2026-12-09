import type { AuthClient } from './auth-client'

export type GuardResult = 'allow' | 'signingIn'

/**
 * Lets a signed-in user through. Otherwise starts sign-in with `fullPath` as the return path
 * and tells the caller to stop the navigation. Waits for the session check first, so a user
 * with a live session is never sent to the sign-in page.
 */
export async function requireSignedIn(fullPath: string, auth: AuthClient): Promise<GuardResult> {
  await auth.init()
  if (auth.state.status === 'signedIn') {
    return 'allow'
  }
  await auth.signIn(fullPath)
  return 'signingIn'
}
