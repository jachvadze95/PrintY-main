import { readonly } from 'vue'
import { useNuxtApp } from '#imports'
import type { AuthClient } from './auth-client'

/** Stand-in on the server: the server never holds a session or a token. */
const serverAuth: AuthClient = {
  state: readonly({ status: 'unknown' }),
  init: async () => {},
  signIn: async () => {},
  signOut: async () => {},
  getAccessToken: async () => undefined,
}

/** The app's `AuthClient`, provided by `plugins/auth.client.ts` in the browser. */
export function useAuth(): AuthClient {
  return (useNuxtApp().$auth as AuthClient | undefined) ?? serverAuth
}
