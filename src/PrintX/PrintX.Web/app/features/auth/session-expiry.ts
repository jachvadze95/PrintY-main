import type { PrintxApiClient } from '@printverse/frontend-shared/api/printx'
import type { AuthClient } from './auth-client'

/**
 * Treats a 401 from `/api` as signed out (ADR 0019): the BFF answers 401 when the session is
 * gone. Any other status, a 503 included, leaves the session alone, so the caller shows its
 * own error state. `auth` and `currentPath` are read at the time of the failure.
 */
export function endSessionOnUnauthorized(
  client: PrintxApiClient,
  auth: () => AuthClient,
  currentPath: () => string,
): void {
  client.interceptors.response.use(async (response) => {
    if (response.status === 401) {
      await auth().handleUnauthorized(currentPath())
    }
    return response
  })
}
