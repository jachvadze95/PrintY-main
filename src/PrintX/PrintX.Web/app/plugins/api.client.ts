import { createPrintxApi } from '@printverse/frontend-shared/api/printx'
import type { AuthClient } from '~/features/auth/auth-client'
import { endSessionOnUnauthorized } from '~/features/auth/session-expiry'

// One PrintX API client per app, on the page's own origin (`/api`, the BFF proxy, ADR 0019). The
// browser holds no token: the BFF adds it from the session cookie. The static header is the
// BFF's CSRF check. A 401 means the session is gone, so the user is sent to sign in.
export default defineNuxtPlugin((nuxtApp) => {
  const printxApi = createPrintxApi({ baseUrl: '', headers: { 'X-PrintX-Request': '1' } })
  const router = useRouter()
  endSessionOnUnauthorized(
    printxApi,
    () => nuxtApp.$auth as AuthClient,
    () => router.currentRoute.value.fullPath,
  )
  return { provide: { printxApi } }
})
