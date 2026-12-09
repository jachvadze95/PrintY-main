import { createKeycloakAuthClient } from '~/features/auth/keycloak-auth-client'

export default defineNuxtPlugin(() => {
  const auth = createKeycloakAuthClient(useRuntimeConfig().public.keycloak, window.location.origin)
  // Not awaited: pages render while the silent session check runs; the auth middleware waits.
  void auth.init()
  return { provide: { auth } }
})
