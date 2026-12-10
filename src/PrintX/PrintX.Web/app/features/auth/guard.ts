import type { AuthClient } from './auth-client'
import { signInUrl } from './return-path'

export type GuardResult = { allow: true } | { allow: false; redirectTo: string }

/**
 * Lets a signed-in user through. Otherwise says where to send them: the BFF sign-in route with
 * `fullPath` as the return path. Runs on the server and in the browser; the caller redirects
 * with a full-page navigation (the route is not a page).
 */
export async function requireSignedIn(fullPath: string, auth: AuthClient): Promise<GuardResult> {
  await auth.init()
  if (auth.state.status === 'signedIn') {
    return { allow: true }
  }
  return { allow: false, redirectTo: signInUrl(fullPath) }
}
