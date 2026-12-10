import type { AuthState } from '~/features/auth/auth-client'
import { BffAuthClient, type BffFetch } from '~/features/auth/bff-auth-client'

// The session is resolved on the server (from the httpOnly cookie, through the BFF's own
// /auth/session route) and handed to the browser in the payload through `useState`. The state
// holds status, name and subject; never a token. The browser does not ask again on load.
export default defineNuxtPlugin(async () => {
  const state = useState<AuthState>('auth', () => ({ status: 'unknown' }))
  const auth = new BffAuthClient({
    state,
    fetch: useRequestFetch() as unknown as BffFetch,
    navigate: (url) => navigateTo(url, { external: true }),
  })
  await auth.init()
  if (import.meta.server) {
    // The HTML carries the user's name: no shared cache may store it.
    useResponseHeader('cache-control').value = 'private, no-store'
  }
  return { provide: { auth } }
})
