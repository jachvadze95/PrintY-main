import { getCurrentInstance, inject, type InjectionKey } from 'vue'
import { useNuxtApp } from '#imports'
import type { AuthClient } from './auth-client'

/** Lets a component tree use another `AuthClient`; tests provide a `FakeAuthClient` here. */
export const authKey: InjectionKey<AuthClient> = Symbol('auth')

/** The app's `AuthClient`, provided by `plugins/auth.ts` on the server and in the browser. */
export function useAuth(): AuthClient {
  const provided = getCurrentInstance() ? inject(authKey, undefined) : undefined
  return provided ?? (useNuxtApp().$auth as AuthClient)
}
