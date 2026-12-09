import { requireSignedIn } from '~/features/auth/guard'
import { useAuth } from '~/features/auth/use-auth'

export default defineNuxtRouteMiddleware(async (to) => {
  if (import.meta.server) {
    return
  }
  if ((await requireSignedIn(to.fullPath, useAuth())) === 'signingIn') {
    return abortNavigation()
  }
})
