import { type Client, createClient, createConfig } from './generated/client'

// The PrintX API client and its generated SDK functions (getCurrentUser, ...) and types.
// Everything under ./generated comes from openapi-ts.config.ts; this is the only
// hand-written API file.
export * from './generated'
export type { Client as PrintxApiClient } from './generated/client'

export interface PrintxApiOptions {
  /** API origin; '' calls the same origin as the page (`/api/v1/...`). */
  baseUrl: string
  /**
   * The caller's current access token, or undefined when signed out. Called only for
   * operations whose OpenAPI entry declares a security requirement; the token is not stored.
   * Omit it when a server adds the token (the PrintX.Web BFF; the browser never holds one).
   */
  getAccessToken?: () => Promise<string | undefined>
  /** Sent on every call, for example the BFF's `X-PrintX-Request: 1` (ADR 0019). */
  headers?: Record<string, string>
  /** Replaces the global fetch, for tests. */
  fetch?: typeof globalThis.fetch
}

/**
 * Creates a client to pass to the SDK functions as `{ client }`. Never use the generated
 * module-level client: on a server, module state is shared across requests.
 */
export function createPrintxApi({
  baseUrl,
  getAccessToken,
  headers,
  fetch,
}: PrintxApiOptions): Client {
  return createClient(
    createConfig({ baseUrl, auth: getAccessToken && (() => getAccessToken()), headers, fetch }),
  )
}
