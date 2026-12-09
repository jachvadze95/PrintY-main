import { describe, expect, it } from 'vitest'
import { sessionMaxAgeSeconds } from '../utils/session-cookies'
import { createSessionStore, newSessionId } from '../utils/session-store'
import { FakeOidcClient } from './fake-oidc-client'
import { memoryStorage } from './memory-storage'

const hour = 60 * 60 * 1000

function setup(start = Date.UTC(2026, 11, 9, 12)) {
  const clock = { now: start }
  const now = () => clock.now
  const storage = memoryStorage()
  const store = createSessionStore(storage, now)
  const oidc = new FakeOidcClient({ now })
  const session = (tokens = oidc.tokens('a')) => ({
    tokens,
    subject: 'user-1',
    name: 'Ada Lovelace',
    createdAt: clock.now,
  })
  return { clock, storage, store, oidc, session }
}

describe('newSessionId', () => {
  it('is 256 random bits, URL-safe, and new every time', () => {
    const ids = new Set(Array.from({ length: 100 }, newSessionId))

    expect(ids.size).toBe(100)
    for (const id of ids) {
      expect(id).toMatch(/^[\w-]{43}$/)
    }
  })
})

describe('SessionStore', () => {
  it('stores and returns a session until the refresh token expires', async () => {
    const { clock, store, session } = setup()
    const created = await store.create('s1', session())

    expect(created.expiresAt).toBe(clock.now + 30 * 60 * 1000)
    expect(await store.get('s1')).toEqual(created)

    clock.now = created.expiresAt
    expect(await store.get('s1')).toBeUndefined()
  })

  it('removes an expired entry when it is read', async () => {
    const { clock, storage, store, session } = setup()
    const created = await store.create('s1', session())

    clock.now = created.expiresAt + 1
    await store.get('s1')

    expect(storage.map.has('s1')).toBe(false)
  })

  it('never keeps a session longer than the 10 hour absolute limit', async () => {
    const { clock, store, oidc, session } = setup()
    const tokens = { ...oidc.tokens('a'), refreshTokenExpiresAt: clock.now + 24 * hour }

    const created = await store.create('s1', session(tokens))

    expect(created.expiresAt).toBe(clock.now + sessionMaxAgeSeconds * 1000)
  })

  it('keeps the absolute limit from sign-in when tokens are refreshed', async () => {
    const { clock, store, oidc, session } = setup()
    const signedInAt = clock.now
    const longLived = (label: string) => ({
      ...oidc.tokens(label),
      refreshTokenExpiresAt: clock.now + 24 * hour,
    })
    await store.create('s1', session(longLived('a')))

    clock.now += 9.9 * hour
    const updated = await store.updateTokens('s1', longLived('b'))

    expect(updated!.expiresAt).toBe(signedInAt + 10 * hour)
    expect(updated!.tokens.accessToken).toBe('access-b')
  })

  it('stores the rotated refresh token and its new expiry', async () => {
    const { clock, store, oidc, session } = setup()
    await store.create('s1', session())

    clock.now += 20 * 60 * 1000
    const updated = await store.updateTokens('s1', oidc.tokens('b'))

    expect(updated!.tokens.refreshToken).toBe('refresh-token-b')
    expect(updated!.expiresAt).toBe(clock.now + 30 * 60 * 1000)
  })

  it('keeps the previous refresh token, ID token and claims when a refresh omits them', async () => {
    const { store, oidc, session } = setup()
    await store.create('s1', session())
    const {
      refreshToken: _r,
      refreshTokenExpiresAt: _e,
      idToken: _i,
      claims: _c,
      ...bare
    } = oidc.tokens('b')

    const updated = await store.updateTokens('s1', bare)

    expect(updated!.tokens).toMatchObject({
      accessToken: 'access-b',
      refreshToken: 'refresh-token-a',
      idToken: 'id-token-a',
      claims: { sub: 'user-1' },
    })
  })

  it('does not resurrect a deleted session on update', async () => {
    const { store, oidc, session } = setup()
    await store.create('s1', session())
    await store.delete('s1')

    expect(await store.updateTokens('s1', oidc.tokens('b'))).toBeUndefined()
    expect(await store.get('s1')).toBeUndefined()
  })

  it('sweeps only expired entries', async () => {
    const { clock, storage, store, oidc, session } = setup()
    await store.create('old', session())
    clock.now += 20 * 60 * 1000
    await store.create('new', session(oidc.tokens('n')))
    clock.now += 15 * 60 * 1000

    expect(await store.sweep()).toBe(1)
    expect([...storage.map.keys()]).toEqual(['new'])
  })
})
