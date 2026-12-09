import { readonly, ref } from 'vue'
import {
  type CurrentUserResponse,
  getCurrentUser,
  type PrintxApiClient,
} from '@printverse/frontend-shared/api/printx'
import { useNuxtApp } from '#imports'

/** `unauthorized`: the API answered 401, so the user must sign in again. */
export type CurrentUserError = 'unauthorized' | 'failed'

/**
 * Loads the signed-in user's subject and roles from `GET /api/v1/me`. Starts at once;
 * `reload()` tries again. Pass `client` in tests; the app uses the `$printxApi` plugin.
 */
export function useCurrentUser(client: PrintxApiClient = useNuxtApp().$printxApi) {
  const data = ref<CurrentUserResponse>()
  const pending = ref(true)
  const error = ref<CurrentUserError>()

  async function reload(): Promise<void> {
    pending.value = true
    error.value = undefined
    try {
      const result = await getCurrentUser({ client })
      if (result.data) {
        data.value = result.data
      } else {
        error.value = result.response?.status === 401 ? 'unauthorized' : 'failed'
      }
    } catch {
      error.value = 'failed'
    } finally {
      pending.value = false
    }
  }

  void reload()

  return {
    data: readonly(data),
    pending: readonly(pending),
    error: readonly(error),
    reload,
  }
}
