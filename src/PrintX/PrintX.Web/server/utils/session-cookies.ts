import { randomUUID } from 'node:crypto'
import {
  deleteCookie,
  getCookie,
  type H3Event,
  type SessionConfig,
  unsealSession,
  updateSession,
} from 'h3'
import type { AuthorizationChecks } from './oidc-client'

/**
 * The BFF's two cookies (ADR 0019, decision 2). Both are sealed with h3's session seal
 * (iron, from NUXT_SESSION_SECRET) and httpOnly:
 * - the session cookie holds only the session id; the tokens stay in the SessionStore;
 * - the transaction cookie holds state, nonce and the PKCE verifier between /auth/login and
 *   /auth/callback, for 10 minutes.
 *
 * Names use the `__Host-Http-` prefix (RFC 10017 §6.1.3.2): Secure, Path=/, no Domain, and
 * settable only through Set-Cookie with HttpOnly. Browsers that do not know `__Http-` still
 * apply the `__Host-` rules, because the name starts with `__Host-`.
 */

/** The realm's SSO maximum: no session outlives it. */
export const sessionMaxAgeSeconds = 10 * 60 * 60
export const transactionMaxAgeSeconds = 10 * 60
export const minimumSecretLength = 32

export interface CookieSettings {
  name: string
  password: string
  maxAgeSeconds: number
  secure: boolean
}

export interface SessionSettings {
  session: CookieSettings
  transaction: CookieSettings
}

export interface SessionSettingsInput {
  /** NUXT_SESSION_SECRET: seal password, at least 32 characters, never committed. */
  secret: string | undefined
  /** The app's own origin, e.g. `https://printx.example` or `http://localhost:5173`. */
  appOrigin: string
  /**
   * Development on plain-http localhost only: drops `Secure` and the `__Host-Http-` prefix,
   * which some browsers refuse over http. Refused for any other origin.
   */
  insecureLocalhost?: boolean
}

export class SessionConfigError extends Error {
  constructor(message: string) {
    super(message)
    this.name = 'SessionConfigError'
  }
}

/** Validates the session config; throws SessionConfigError so the server fails at startup. */
export function resolveSessionSettings(input: SessionSettingsInput): SessionSettings {
  const secret = input.secret ?? ''
  if (secret.length < minimumSecretLength) {
    throw new SessionConfigError(
      `NUXT_SESSION_SECRET must be at least ${minimumSecretLength} characters.`,
    )
  }
  let origin: URL
  try {
    origin = new URL(input.appOrigin)
  } catch {
    throw new SessionConfigError('The app origin is not a valid URL.')
  }
  const localhost = origin.protocol === 'http:' && origin.hostname === 'localhost'
  if (input.insecureLocalhost && !localhost) {
    throw new SessionConfigError('Insecure session cookies are allowed only on http://localhost.')
  }
  if (origin.protocol !== 'https:' && !localhost) {
    throw new SessionConfigError('The app origin must use https (http only on localhost).')
  }
  const secure = !input.insecureLocalhost
  const prefix = secure ? '__Host-Http-' : ''
  return {
    session: {
      name: `${prefix}printx_session`,
      password: secret,
      maxAgeSeconds: sessionMaxAgeSeconds,
      secure,
    },
    transaction: {
      name: `${prefix}printx_signin`,
      password: secret,
      maxAgeSeconds: transactionMaxAgeSeconds,
      secure,
    },
  }
}

function h3Config(settings: CookieSettings): SessionConfig {
  return {
    name: settings.name,
    password: settings.password,
    maxAge: settings.maxAgeSeconds,
    // readSealed reads the cookie itself and never calls getSession, so the header is not read
    // today; this only keeps h3's default `x-<name>-session` header off if getSession is used.
    sessionHeader: false,
    cookie: cookieAttributes(settings),
  }
}

/** Lax, not Strict: a user arriving from another site or from Keycloak stays signed in. */
function cookieAttributes(settings: CookieSettings) {
  return {
    httpOnly: true,
    secure: settings.secure,
    sameSite: 'lax' as const,
    path: '/',
  }
}

async function readSealed<T>(event: H3Event, settings: CookieSettings): Promise<T | undefined> {
  const sealed = getCookie(event, settings.name)
  if (!sealed) {
    return undefined
  }
  try {
    const session = await unsealSession(event, h3Config(settings), sealed)
    return session.data as T | undefined
  } catch {
    // Tampered, sealed with another secret, or older than maxAge.
    return undefined
  }
}

/** Always a new sealed value with a new creation time, never a merge into the old one. */
async function writeSealed<T extends object>(event: H3Event, settings: CookieSettings, data: T) {
  event.context.sessions ??= Object.create(null)
  event.context.sessions![settings.name] = { id: randomUUID(), createdAt: Date.now(), data }
  await updateSession(event, h3Config(settings))
}

function clearSealed(event: H3Event, settings: CookieSettings): void {
  delete event.context.sessions?.[settings.name]
  deleteCookie(event, settings.name, cookieAttributes(settings))
}

export async function readSessionId(event: H3Event, settings: SessionSettings) {
  const data = await readSealed<{ sessionId?: unknown }>(event, settings.session)
  return typeof data?.sessionId === 'string' ? data.sessionId : undefined
}

/** Call only with a session id created for this sign-in (no fixation). */
export function writeSessionId(event: H3Event, settings: SessionSettings, sessionId: string) {
  return writeSealed(event, settings.session, { sessionId })
}

export function clearSessionCookie(event: H3Event, settings: SessionSettings): void {
  clearSealed(event, settings.session)
}

/** The sign-in in progress: the checks for the callback and where to return afterwards. */
export interface SignInTransaction extends AuthorizationChecks {
  returnTo: string
}

export async function readTransaction(event: H3Event, settings: SessionSettings) {
  const data = await readSealed<Partial<SignInTransaction>>(event, settings.transaction)
  const { state, nonce, codeVerifier, returnTo } = data ?? {}
  if (![state, nonce, codeVerifier, returnTo].every((value) => typeof value === 'string')) {
    return undefined
  }
  return { state, nonce, codeVerifier, returnTo } as SignInTransaction
}

export function writeTransaction(
  event: H3Event,
  settings: SessionSettings,
  transaction: SignInTransaction,
) {
  return writeSealed(event, settings.transaction, { ...transaction })
}

export function clearTransaction(event: H3Event, settings: SessionSettings): void {
  clearSealed(event, settings.transaction)
}
