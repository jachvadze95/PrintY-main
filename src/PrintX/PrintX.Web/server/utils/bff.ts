import { useRuntimeConfig, useStorage } from 'nitropack/runtime'
import type { OidcClient } from './oidc-client'
import { createOpenidOidcClient } from './openid-oidc-client'
import { resolveSessionSettings, SessionConfigError, type SessionSettings } from './session-cookies'
import { createSessionStore, type SessionStore } from './session-store'
import { type AccessTokenSource, createAccessTokenSource } from './token-refresh'

/** Everything the BFF routes need; tests build one with fakes (server/tests/bff-harness.ts). */
export interface Bff {
  /** The app's own origin; redirect URIs and the CSRF Origin check use it, never the Host header. */
  appOrigin: string
  /** PrintX.Api base URL (server-only config); the only upstream of the /api proxy. */
  apiUrl: string
  settings: SessionSettings
  store: SessionStore
  oidc: OidcClient
  tokens: AccessTokenSource
  /** Upstream calls of the proxy; replaced in tests. */
  fetch: typeof globalThis.fetch
  log: (message: string) => void
  now: () => number
}

let bff: Bff | undefined

/**
 * The BFF built from server-only runtime config (`NUXT_OIDC_*`, `NUXT_SESSION_*`,
 * `NUXT_APP_ORIGIN`, `NUXT_PRINTX_API_URL`), once per server. Throws SessionConfigError when
 * the seal password or the dev flag is invalid; the dev flag is refused outright outside
 * `nuxt dev`, whatever the origin.
 */
export function useBff(): Bff {
  if (bff) {
    return bff
  }
  const config = useRuntimeConfig()
  if (config.session.insecureLocalhost && !import.meta.dev) {
    throw new SessionConfigError('NUXT_SESSION_INSECURE_LOCALHOST is allowed only in development.')
  }
  const appOrigin = config.appOrigin
  const settings = resolveSessionSettings({
    secret: config.session.secret,
    appOrigin,
    insecureLocalhost: config.session.insecureLocalhost,
  })
  const log = (message: string) => console.warn(`[bff] ${message}`)
  const store = createSessionStore(useStorage('printx-sessions'))
  const oidc = createOpenidOidcClient({
    issuer: config.oidc.issuer,
    clientId: config.oidc.clientId,
    clientSecret: config.oidc.clientSecret,
  })
  bff = {
    appOrigin,
    apiUrl: config.printxApiUrl,
    settings,
    store,
    oidc,
    tokens: createAccessTokenSource({ store, oidc, log }),
    fetch: globalThis.fetch,
    log,
    now: Date.now,
  }
  return bff
}
