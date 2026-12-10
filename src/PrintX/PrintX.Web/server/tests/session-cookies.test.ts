import { createApp, eventHandler, toWebHandler } from 'h3'
import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  clearSessionCookie,
  clearTransaction,
  readSessionId,
  readTransaction,
  resolveSessionSettings,
  SessionConfigError,
  type SessionSettings,
  writeSessionId,
  writeTransaction,
} from '../utils/session-cookies'

const secret = 'a-test-only-seal-password-of-40-chars!!!'
const production = resolveSessionSettings({ secret, appOrigin: 'https://printx.example' })

/** A tiny h3 app around the helpers: `/write`, `/read`, `/clear`, and the same for `/tx-*`. */
function server(settings: SessionSettings = production) {
  const app = createApp()
  app.use(
    '/write',
    eventHandler(async (event) => {
      await writeSessionId(event, settings, 'session-123')
      return 'ok'
    }),
  )
  app.use(
    '/read',
    eventHandler(async (event) => ({ sessionId: (await readSessionId(event, settings)) ?? null })),
  )
  app.use(
    '/clear',
    eventHandler((event) => {
      clearSessionCookie(event, settings)
      return 'ok'
    }),
  )
  app.use(
    '/tx-write',
    eventHandler(async (event) => {
      await writeTransaction(event, settings, {
        state: 's',
        nonce: 'n',
        codeVerifier: 'v',
        returnTo: '/profile',
      })
      return 'ok'
    }),
  )
  app.use(
    '/tx-read',
    eventHandler(async (event) => ({ tx: (await readTransaction(event, settings)) ?? null })),
  )
  app.use(
    '/tx-clear',
    eventHandler((event) => {
      clearTransaction(event, settings)
      return 'ok'
    }),
  )
  const handler = toWebHandler(app)
  return (path: string, headers: Record<string, string> = {}) =>
    handler(new Request(`https://printx.example${path}`, { headers }))
}

/** `name=value` of the first Set-Cookie header, to send back as a Cookie header. */
function cookieOf(response: Response): string {
  return response.headers.getSetCookie()[0]!.split(';')[0]!
}

afterEach(() => {
  vi.useRealTimers()
})

describe('resolveSessionSettings', () => {
  it('uses __Host-Http- names with Secure for an https origin', () => {
    expect(production.session).toMatchObject({ name: '__Host-Http-printx_session', secure: true })
    expect(production.transaction).toMatchObject({
      name: '__Host-Http-printx_signin',
      secure: true,
      maxAgeSeconds: 600,
    })
    expect(production.session.maxAgeSeconds).toBe(36_000)
  })

  it('keeps the secure names on http://localhost unless the dev flag is set', () => {
    const settings = resolveSessionSettings({ secret, appOrigin: 'http://localhost:5173' })

    expect(settings.session).toMatchObject({ name: '__Host-Http-printx_session', secure: true })
  })

  it('drops Secure and the prefix on http://localhost with the dev flag', () => {
    const settings = resolveSessionSettings({
      secret,
      appOrigin: 'http://localhost:5173',
      insecureLocalhost: true,
    })

    expect(settings.session).toMatchObject({ name: 'printx_session', secure: false })
    expect(settings.transaction).toMatchObject({ name: 'printx_signin', secure: false })
  })

  it.each([
    'https://printx.example',
    'https://localhost:5173',
    'http://127.0.0.1:5173',
    'http://localhost.evil.example',
  ])('refuses the dev flag for %s', (appOrigin) => {
    expect(() => resolveSessionSettings({ secret, appOrigin, insecureLocalhost: true })).toThrow(
      SessionConfigError,
    )
  })

  it.each([undefined, '', 'x'.repeat(31)])('refuses a seal password shorter than 32 (%s)', (s) => {
    expect(() =>
      resolveSessionSettings({ secret: s, appOrigin: 'https://printx.example' }),
    ).toThrow('NUXT_SESSION_SECRET must be at least 32 characters.')
  })

  it('accepts a 32-character seal password', () => {
    expect(() =>
      resolveSessionSettings({ secret: 'x'.repeat(32), appOrigin: 'https://printx.example' }),
    ).not.toThrow()
  })

  it.each(['http://printx.example', 'not a url'])('refuses the app origin %s', (appOrigin) => {
    expect(() => resolveSessionSettings({ secret, appOrigin })).toThrow(SessionConfigError)
  })

  it('never puts the secret in an error message', () => {
    const resolve = () =>
      resolveSessionSettings({ secret: 'short-secret', appOrigin: 'https://printx.example' })

    expect(resolve).toThrow(SessionConfigError)
    expect(resolve).not.toThrow(/short-secret/)
  })
})

describe('session cookie', () => {
  it('is __Host-Http-, HttpOnly, Secure, SameSite=Lax, Path=/ and has no Domain', async () => {
    const response = await server()('/write')

    const [cookie] = response.headers.getSetCookie()
    const attributes = cookie!.split('; ').slice(1)
    expect(cookie).toMatch(/^__Host-Http-printx_session=[^;]+;/)
    expect(attributes).toEqual(
      expect.arrayContaining(['Path=/', 'HttpOnly', 'Secure', 'SameSite=Lax']),
    )
    expect(attributes.some((attribute) => /^Domain=/i.test(attribute))).toBe(false)
  })

  it('seals the session id: the cookie value does not contain it', async () => {
    const response = await server()('/write')

    expect(cookieOf(response)).not.toContain('session-123')
  })

  it('reads back the session id it wrote', async () => {
    const request = server()
    const cookie = cookieOf(await request('/write'))

    const response = await request('/read', { cookie })

    expect(await response.json()).toEqual({ sessionId: 'session-123' })
  })

  it('does not set a cookie when reading without one', async () => {
    const response = await server()('/read')

    expect(await response.json()).toEqual({ sessionId: null })
    expect(response.headers.getSetCookie()).toEqual([])
  })

  it('ignores a tampered cookie', async () => {
    const request = server()
    const cookie = cookieOf(await request('/write'))

    const response = await request('/read', { cookie: `${cookie.slice(0, -2)}xx` })

    expect(await response.json()).toEqual({ sessionId: null })
  })

  it('ignores a cookie sealed with another secret', async () => {
    const other = resolveSessionSettings({
      secret: 'another-seal-password-also-40-characters',
      appOrigin: 'https://printx.example',
    })
    const cookie = cookieOf(await server(other)('/write'))

    const response = await server()('/read', { cookie })

    expect(await response.json()).toEqual({ sessionId: null })
  })

  // readSealed reads only the cookie and never calls h3's getSession, so this pins the read
  // path; `sessionHeader: false` in h3Config is not what blocks the header.
  it('ignores the sealed value in an h3 session header; only the cookie counts', async () => {
    const request = server()
    const sealed = cookieOf(await request('/write'))
      .split('=')
      .slice(1)
      .join('=')

    const response = await request('/read', {
      'x-__host-http-printx_session-session': sealed,
    })

    expect(await response.json()).toEqual({ sessionId: null })
  })

  it('ignores a cookie older than 10 hours', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(Date.UTC(2026, 11, 9, 8))
    const request = server()
    const cookie = cookieOf(await request('/write'))

    vi.setSystemTime(Date.UTC(2026, 11, 9, 18, 0, 1))
    const response = await request('/read', { cookie })

    expect(await response.json()).toEqual({ sessionId: null })
  })

  it('is cleared with the same attributes and Max-Age=0', async () => {
    const response = await server()('/clear')

    const [cookie] = response.headers.getSetCookie()
    expect(cookie).toMatch(/^__Host-Http-printx_session=;/)
    expect(cookie).toContain('Max-Age=0')
    expect(cookie).toContain('Secure')
    expect(cookie).toContain('Path=/')
  })

  it('uses the plain name without Secure with the localhost dev flag', async () => {
    const settings = resolveSessionSettings({
      secret,
      appOrigin: 'http://localhost:5173',
      insecureLocalhost: true,
    })

    const [cookie] = (await server(settings)('/write')).headers.getSetCookie()

    expect(cookie).toMatch(/^printx_session=/)
    expect(cookie).not.toContain('Secure')
    expect(cookie).toContain('HttpOnly')
  })
})

describe('sign-in transaction cookie', () => {
  it('round-trips state, nonce, verifier and the return path, sealed', async () => {
    const request = server()
    const written = await request('/tx-write')
    const cookie = cookieOf(written)

    const response = await request('/tx-read', { cookie })

    expect(cookie).toMatch(/^__Host-Http-printx_signin=/)
    expect(cookie).not.toContain('verifier')
    expect(await response.json()).toEqual({
      tx: { state: 's', nonce: 'n', codeVerifier: 'v', returnTo: '/profile' },
    })
  })

  it('expires after 10 minutes', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(Date.UTC(2026, 11, 9, 12))
    const request = server()
    const cookie = cookieOf(await request('/tx-write'))

    vi.setSystemTime(Date.UTC(2026, 11, 9, 12, 10, 1))
    const response = await request('/tx-read', { cookie })

    expect(await response.json()).toEqual({ tx: null })
  })

  // Both cookies are sealed with the same password, so the seal alone does not tell them
  // apart: the shape checks in readSessionId and readTransaction do.
  it('is not accepted as a session cookie, nor the other way round (shape checks)', async () => {
    const request = server()
    const tx = cookieOf(await request('/tx-write'))
    const session = cookieOf(await request('/write'))
    const swapped = (cookie: string, name: string) =>
      `${name}=${cookie.split('=').slice(1).join('=')}`

    const asSession = await request('/read', { cookie: swapped(tx, '__Host-Http-printx_session') })
    const asTx = await request('/tx-read', {
      cookie: swapped(session, '__Host-Http-printx_signin'),
    })

    expect(await asSession.json()).toEqual({ sessionId: null })
    expect(await asTx.json()).toEqual({ tx: null })
  })

  it('is cleared with Max-Age=0', async () => {
    const [cookie] = (await server()('/tx-clear')).headers.getSetCookie()

    expect(cookie).toMatch(/^__Host-Http-printx_signin=;/)
    expect(cookie).toContain('Max-Age=0')
  })
})
