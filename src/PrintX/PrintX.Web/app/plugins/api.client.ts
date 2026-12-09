import { createPrintxApi } from '@printverse/frontend-shared/api/printx'
import { useAuth } from '~/features/auth/use-auth'

// One PrintX API client per app, on the page's own origin (`/api`, ADR 0019). In development
// Nitro's devProxy forwards `/api` to PrintX.Api (nuxt.config.ts) until the BFF route (#152).
// The token is asked for per secured call and never stored here; it stays in the AuthClient.
export default defineNuxtPlugin((nuxtApp) => {
  const printxApi = createPrintxApi({
    baseUrl: '',
    getAccessToken: () => nuxtApp.runWithContext(() => useAuth().getAccessToken()),
  })
  return { provide: { printxApi } }
})
