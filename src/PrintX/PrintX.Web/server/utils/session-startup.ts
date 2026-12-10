import { resolveSessionSettings, SessionConfigError, type SessionSettings } from './session-cookies'

export interface BffSessionConfig {
  appOrigin: string
  session: { secret: string | undefined; insecureLocalhost: boolean }
}

/**
 * Validates the BFF session config and returns the cookie settings. The insecure-localhost
 * flag is refused outside `nuxt dev`, whatever the origin. Throws SessionConfigError.
 */
export function resolveBffSessionSettings(config: BffSessionConfig, dev: boolean): SessionSettings {
  if (config.session.insecureLocalhost && !dev) {
    throw new SessionConfigError('NUXT_SESSION_INSECURE_LOCALHOST is allowed only in development.')
  }
  return resolveSessionSettings({
    secret: config.session.secret,
    appOrigin: config.appOrigin,
    insecureLocalhost: config.session.insecureLocalhost,
  })
}
