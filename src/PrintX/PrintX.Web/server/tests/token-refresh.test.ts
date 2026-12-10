import { describe, expect, it } from 'vitest'
import { OidcError } from '../utils/oidc-client'
import { createSessionStore } from '../utils/session-store'
import { createAccessTokenSource } from '../utils/token-refresh'
import { FakeOidcClient } from './fake-oidc-client'
import { memoryStorage } from './memory-storage'

const unavailable = () => new OidcError('unavailable', 'Keycloak could not be reached.')

/** Waits until every pending promise callback has run. */
const settle = () => new Promise((resolve) => setTimeout(resolve, 0))

async function setup() {
  const clock = { now: Date.UTC(2026, 11, 9, 12) }
  const now = () => clock.now
  const storage = memoryStorage()
  /** When set, the next storage read waits for it: a slow storage driver. */
  const slowRead: { gate?: Promise<void> } = {}
  const getItem = storage.getItem
  storage.getItem = async <T>(key: string) => {
    const gate = slowRead.gate
    slowRead.gate = undefined
    const value = await getItem<T>(key)
    await gate
    return value
  }
  const store = createSessionStore(storage, now)
  const oidc = new FakeOidcClient({ now, accessTokenSeconds: 300 })
  const logs: string[] = []
  const source = createAccessTokenSource({ store, oidc, now, log: (line) => logs.push(line) })
  await store.create('s1', {
    tokens: oidc.tokens('signin'),
    subject: 'user-1',
    createdAt: clock.now,
  })
  /** Moves the clock to `seconds` before the access token expires. */
  const leftOnToken = (seconds: number) => {
    clock.now = Date.UTC(2026, 11, 9, 12) + (300 - seconds) * 1000
  }
  return { clock, store, oidc, source, logs, leftOnToken, slowRead }
}

describe('access token source', () => {
  it('returns the stored token while more than 30 s are left', async () => {
    const { source, oidc, leftOnToken } = await setup()
    leftOnToken(31)

    const result = await source.get('s1')

    expect(result).toMatchObject({ status: 'ok', accessToken: 'access-signin' })
    expect(oidc.refreshCalls).toEqual([])
  })

  it('refreshes at 30 s or less and stores the rotated refresh token', async () => {
    const { source, oidc, store, leftOnToken } = await setup()
    leftOnToken(30)

    const result = await source.get('s1')

    expect(oidc.refreshCalls).toEqual(['refresh-token-signin'])
    expect(result).toMatchObject({ status: 'ok', accessToken: 'access-refresh-1' })
    expect((await store.get('s1'))!.tokens.refreshToken).toBe('refresh-token-refresh-1')
  })

  it('refreshes once for concurrent requests of the same session (single flight)', async () => {
    const { source, oidc, leftOnToken } = await setup()
    leftOnToken(5)
    let release!: () => void
    oidc.refreshGate = new Promise((resolve) => (release = resolve))

    const pending = Array.from({ length: 5 }, () => source.get('s1'))
    await settle()
    release()
    const results = await Promise.all(pending)

    expect(oidc.refreshCalls).toHaveLength(1)
    expect(new Set(results.map((result) => result.status === 'ok' && result.accessToken))).toEqual(
      new Set(['access-refresh-1']),
    )
  })

  it('refreshes with the stored token when a slow read finishes after another refresh', async () => {
    const { source, oidc, leftOnToken, slowRead } = await setup()
    leftOnToken(5)
    let releaseRead!: () => void
    slowRead.gate = new Promise((resolve) => (releaseRead = resolve))

    const slow = source.get('s1')
    const fast = await source.get('s1')
    releaseRead()
    const late = await slow

    expect(fast).toMatchObject({ status: 'ok', accessToken: 'access-refresh-1' })
    expect(oidc.refreshCalls).toEqual(['refresh-token-signin'])
    expect(late).toMatchObject({ status: 'ok', accessToken: 'access-refresh-1' })
  })

  it('signs every waiter out once on invalid_grant and keeps the session deleted', async () => {
    const { source, oidc, store, leftOnToken } = await setup()
    leftOnToken(5)
    let release!: () => void
    oidc.refreshGate = new Promise((resolve) => (release = resolve))
    oidc.refreshOutcomes.push(new OidcError('invalid_grant', 'Keycloak rejected the refresh.'))

    const pending = Array.from({ length: 3 }, () => source.get('s1'))
    await settle()
    release()
    const results = await Promise.all(pending)

    expect(results).toEqual([
      { status: 'signedOut' },
      { status: 'signedOut' },
      { status: 'signedOut' },
    ])
    expect(oidc.refreshCalls).toHaveLength(1)
    expect(await store.get('s1')).toBeUndefined()
  })

  it('signs every waiter out when the session is deleted during a refresh', async () => {
    const { source, oidc, store, leftOnToken } = await setup()
    leftOnToken(5)
    let release!: () => void
    oidc.refreshGate = new Promise((resolve) => (release = resolve))

    const pending = Array.from({ length: 3 }, () => source.get('s1'))
    await settle()
    await store.delete('s1')
    release()
    const results = await Promise.all(pending)

    expect(results).toEqual([
      { status: 'signedOut' },
      { status: 'signedOut' },
      { status: 'signedOut' },
    ])
    expect(await store.get('s1')).toBeUndefined()
  })

  it('logs a failure that is not a Keycloak answer as error and signs out', async () => {
    const { source, oidc, store, logs, leftOnToken } = await setup()
    leftOnToken(5)
    oidc.refresh = async () => {
      throw new Error('storage failed')
    }

    expect(await source.get('s1')).toEqual({ status: 'signedOut' })
    expect(await store.get('s1')).toBeUndefined()
    expect(logs).toEqual(['Token refresh failed (error, attempt 1).'])
  })

  it('uses the new token afterwards without refreshing again', async () => {
    const { source, oidc, leftOnToken } = await setup()
    leftOnToken(5)
    await source.get('s1')

    const result = await source.get('s1')

    expect(result).toMatchObject({ status: 'ok', accessToken: 'access-refresh-1' })
    expect(oidc.refreshCalls).toHaveLength(1)
  })

  it('refreshes sessions independently', async () => {
    const { source, oidc, store, clock, leftOnToken } = await setup()
    await store.create('s2', {
      tokens: oidc.tokens('second'),
      subject: 'user-2',
      createdAt: clock.now,
    })
    leftOnToken(5)

    await Promise.all([source.get('s1'), source.get('s2')])

    expect(oidc.refreshCalls.sort()).toEqual(['refresh-token-second', 'refresh-token-signin'])
  })

  it('signs out when the refreshed ID token names another subject (OIDC Core 12.2)', async () => {
    const { source, oidc, store, logs, leftOnToken } = await setup()
    leftOnToken(5)
    const refresh = oidc.refresh.bind(oidc)
    oidc.refresh = async (token) => {
      const tokens = await refresh(token)
      return { ...tokens, claims: { sub: 'user-2', name: 'Someone Else' } }
    }

    expect(await source.get('s1')).toEqual({ status: 'signedOut' })
    expect(await store.get('s1')).toBeUndefined()
    expect(logs).toEqual(['Token refresh failed (rejected, attempt 1).'])
  })

  it('accepts a refresh without an ID token and keeps the session subject', async () => {
    const { source, oidc, store, leftOnToken } = await setup()
    leftOnToken(5)
    const refresh = oidc.refresh.bind(oidc)
    oidc.refresh = async (token) => ({ ...(await refresh(token)), claims: undefined })

    expect(await source.get('s1')).toMatchObject({ status: 'ok' })
    expect((await store.get('s1'))!.subject).toBe('user-1')
  })

  it('deletes the session and signs out on invalid_grant', async () => {
    const { source, oidc, store, leftOnToken } = await setup()
    leftOnToken(5)
    oidc.refreshOutcomes.push(new OidcError('invalid_grant', 'Keycloak rejected the refresh.'))

    expect(await source.get('s1')).toEqual({ status: 'signedOut' })
    expect(await store.get('s1')).toBeUndefined()
  })

  it('retries once after a network error or 5xx', async () => {
    const { source, oidc, leftOnToken } = await setup()
    leftOnToken(5)
    oidc.refreshOutcomes.push(unavailable())

    const result = await source.get('s1')

    expect(oidc.refreshCalls).toHaveLength(2)
    expect(result).toMatchObject({ status: 'ok', accessToken: 'access-refresh-2' })
  })

  it('answers unavailable after the retry fails and keeps the session', async () => {
    const { source, oidc, store, logs, leftOnToken } = await setup()
    leftOnToken(5)
    oidc.refreshOutcomes.push(unavailable(), unavailable())

    expect(await source.get('s1')).toEqual({ status: 'unavailable' })
    expect(oidc.refreshCalls).toHaveLength(2)
    expect(await store.get('s1')).toBeDefined()
    expect(logs).toEqual([
      'Token refresh failed (unavailable, attempt 1).',
      'Token refresh failed (unavailable, attempt 2).',
    ])
  })

  it('tries again on the next request after being unavailable', async () => {
    const { source, oidc, leftOnToken } = await setup()
    leftOnToken(5)
    oidc.refreshOutcomes.push(unavailable(), unavailable())
    await source.get('s1')

    const result = await source.get('s1')

    expect(result).toMatchObject({ status: 'ok' })
    expect(oidc.refreshCalls).toHaveLength(3)
  })

  it('signs out when the session is unknown or expired', async () => {
    const { source, clock } = await setup()

    expect(await source.get('missing')).toEqual({ status: 'signedOut' })
    clock.now += 31 * 60 * 1000
    expect(await source.get('s1')).toEqual({ status: 'signedOut' })
  })

  it('signs out when there is no refresh token to use', async () => {
    const { source, store, oidc, clock, leftOnToken } = await setup()
    const { refreshToken: _r, ...withoutRefresh } = oidc.tokens('x')
    await store.create('s3', { tokens: withoutRefresh, subject: 'user-3', createdAt: clock.now })
    leftOnToken(5)

    expect(await source.get('s3')).toEqual({ status: 'signedOut' })
    expect(oidc.refreshCalls).toEqual([])
  })
})
