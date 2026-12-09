import type { PrintxApiClient } from '@printverse/frontend-shared/api/printx'
import { useNuxtApp } from '#imports'

/**
 * The app's PrintX API client from `plugins/api.client.ts`, or undefined where the plugin has
 * not run (on the server). Callers pass it to the SDK functions as `{ client }`.
 */
export function usePrintxApi(): PrintxApiClient | undefined {
  return useNuxtApp().$printxApi as PrintxApiClient | undefined
}
