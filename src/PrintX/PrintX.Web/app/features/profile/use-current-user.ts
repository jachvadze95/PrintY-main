import { readonly, ref } from 'vue'
import {
  type CurrentUserResponse,
  getCurrentUser,
  type PrintxApiClient,
} from '@printverse/frontend-shared/api/printx'
import { usePrintxApi } from '~/features/api/use-printx-api'

/** `unauthorized`: the API answered 401, so the user must sign in again. */
export type CurrentUserError = 'unauthorized' | 'failed'

/**
 * Loads the signed-in user's subject and roles from `GET /api/v1/me`. Starts at once;
 * `reload()` tries again. Pass `client` in tests; the app uses the `$printxApi` plugin.
 * Throws when there is no client, rather than letting a call go out without one.
 */
export function useCurrentUser(client?: PrintxApiClient) {
  const found = client ?? usePrintxApi()
  if (!found && import.meta.server) {
    // plugins/api.client.ts runs only in the browser. The server renders the loading state and
    // the browser loads the data once it hydrates.
    return {
      data: readonly(ref<CurrentUserResponse>()),
      pending: readonly(ref(true)),
      error: readonly(ref<CurrentUserError>()),
      reload: async () => {},
    }
  }
  if (!found) {
    throw new Error(
      'useCurrentUser: $printxApi is missing (plugins/api.client.ts runs only in the browser).',
    )
  }
  const api: PrintxApiClient = found
  const data = ref<CurrentUserResponse>()
  const pending = ref(true)
  const error = ref<CurrentUserError>()

  async function reload(): Promise<void> {
    pending.value = true
    error.value = undefined
    try {
      const result = await getCurrentUser({ client: api })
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
