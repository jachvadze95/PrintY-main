import { randomBytes } from 'node:crypto'
import type { OidcTokens } from './oidc-client'
import { sessionMaxAgeSeconds } from './session-cookies'

/**
 * Server-side sessions (ADR 0019, decision 3): the tokens live here, keyed by a random
 * session id; the browser holds only the sealed id. In memory on Nitro storage for now, so a
 * restart signs everyone out. A shared store (more than one instance) also needs a refresh
 * lock across instances, or two instances race the realm's refresh-token rotation; see
 * token-refresh.ts.
 *
 * `updateTokens` reads and then writes without a lock. With the in-memory driver both steps
 * finish in the same event-loop turn; with a slow or remote driver, a `delete` (sign-out)
 * that lands between them is undone by the write and the session comes back. A driver
 * switch therefore also needs a compare-and-set or a lock here.
 */

export interface StoredSession {
  tokens: OidcTokens
  /** `sub` of the signed-in user. */
  subject: string
  /** Display name for the header (name, preferred_username or email). */
  name?: string
  /** Epoch milliseconds. */
  createdAt: number
  /** Epoch milliseconds: the refresh token's expiry, capped at createdAt + 10 h. */
  expiresAt: number
}

export interface SessionStore {
  /** The live session, or undefined when unknown or expired (an expired entry is removed). */
  get(sessionId: string): Promise<StoredSession | undefined>
  /** Stores a new session for freshly issued tokens. */
  create(sessionId: string, session: Omit<StoredSession, 'expiresAt'>): Promise<StoredSession>
  /** Replaces the tokens after a refresh; the absolute limit from createdAt still applies. */
  updateTokens(sessionId: string, tokens: OidcTokens): Promise<StoredSession | undefined>
  delete(sessionId: string): Promise<void>
  /** Removes every expired entry; returns how many. */
  sweep(): Promise<number>
}

/** The part of Nitro's `useStorage()` (unstorage) the store needs. */
export interface KeyValueStorage {
  getItem<T = unknown>(key: string): Promise<T | null>
  setItem(key: string, value: unknown): Promise<void>
  removeItem(key: string): Promise<void>
  getKeys(base?: string): Promise<string[]>
}

/** 256 random bits, URL-safe. A new one for every sign-in, so a session id is never fixed in advance. */
export function newSessionId(): string {
  return randomBytes(32).toString('base64url')
}

export function createSessionStore(
  storage: KeyValueStorage,
  now: () => number = Date.now,
): SessionStore {
  const expiresAt = (session: Omit<StoredSession, 'expiresAt'>) =>
    Math.min(
      session.createdAt + sessionMaxAgeSeconds * 1000,
      session.tokens.refreshTokenExpiresAt ?? Number.POSITIVE_INFINITY,
    )

  async function get(sessionId: string) {
    const session = await storage.getItem<StoredSession>(sessionId)
    if (!session) {
      return undefined
    }
    if (session.expiresAt <= now()) {
      await storage.removeItem(sessionId)
      return undefined
    }
    return session
  }

  return {
    get,

    async create(sessionId, session) {
      const stored = { ...session, expiresAt: expiresAt(session) }
      await storage.setItem(sessionId, stored)
      return stored
    },

    async updateTokens(sessionId, tokens) {
      const current = await get(sessionId)
      if (!current) {
        return undefined
      }
      // A refresh response without a new refresh token keeps the old one (and its expiry).
      const merged: OidcTokens = {
        ...tokens,
        refreshToken: tokens.refreshToken ?? current.tokens.refreshToken,
        refreshTokenExpiresAt: tokens.refreshToken
          ? tokens.refreshTokenExpiresAt
          : current.tokens.refreshTokenExpiresAt,
        idToken: tokens.idToken ?? current.tokens.idToken,
        claims: tokens.claims ?? current.tokens.claims,
      }
      const updated = { ...current, tokens: merged }
      const stored = { ...updated, expiresAt: expiresAt(updated) }
      await storage.setItem(sessionId, stored)
      return stored
    },

    async delete(sessionId) {
      await storage.removeItem(sessionId)
    },

    async sweep() {
      let removed = 0
      for (const key of await storage.getKeys()) {
        const session = await storage.getItem<StoredSession>(key)
        if (!session || session.expiresAt <= now()) {
          await storage.removeItem(key)
          removed++
        }
      }
      return removed
    },
  }
}
