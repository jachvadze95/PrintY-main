import { requireSignedIn } from '~/features/auth/guard'
import { useAuth } from '~/features/auth/use-auth'

// Runs on the server too: a signed-out user is redirected before any page HTML is sent.
export default defineNuxtRouteMiddleware(async (to) => {
  const result = await requireSignedIn(to.fullPath, useAuth())
  if (!result.allow) {
    return navigateTo(result.redirectTo, { external: true })
  }
})
