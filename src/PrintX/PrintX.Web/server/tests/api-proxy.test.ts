import { describe, expect, it } from 'vitest'
import { maxResponseBytes, upstreamUrl } from '../utils/api-proxy'
import { OidcError } from '../utils/oidc-client'
import {
  apiUrl,
  appOrigin,
  bffHarness,
  sameOrigin,
  sessionCookieName,
  setCookie,
} from './bff-harness'

describe('upstreamUrl', () => {
  it('keeps the path and query under the fixed upstream', () => {
    expect(upstreamUrl(apiUrl, '/api/models/7?page=2')?.href).toBe(`${apiUrl}/api/models/7?page=2`)
  })

  it('keeps a base path on the upstream', () => {
    expect(upstreamUrl('http://api.internal/printx/', '/api/me')?.href).toBe(
      'http://api.internal/printx/api/me',
    )
  })

  it.each([
    '/api/../admin',
    '/api/%2e%2e/admin',
    '/api/a/%2E%2E/%2e%2e/admin',
    '/api/a%2fb',
    '/api/a%5cb',
    '/api/a\\b',
    '/api/./x',
    '/api/a%00b',
    '/api/%E0%A4%A',
    '/apiother',
    '/other',
  ])('refuses %s', (path) => {
    expect(upstreamUrl(apiUrl, path)).toBeUndefined()
  })

  it('never takes the host from the request path', () => {
    expect(upstreamUrl(apiUrl, '/api//evil.example/x')?.origin).toBe(apiUrl)
  })
})

describe('/api/** proxy', () => {
  it('forwards an anonymous GET without Authorization', async () => {
    const { request, calls } = bffHarness()

    const response = await request('/api/models?page=1', { headers: sameOrigin() })

    expect(response.status).toBe(200)
    expect(calls).toHaveLength(1)
    expect(calls[0]!.url).toBe(`${apiUrl}/api/models?page=1`)
    expect(calls[0]!.headers.get('authorization')).toBeNull()
  })

  it('attaches the session access token', async () => {
    const { signIn, request, calls } = bffHarness()
    const { sessionCookie } = await signIn()

    await request('/api/me', { headers: sameOrigin({ cookie: sessionCookie }) })

    expect(calls[0]!.headers.get('authorization')).toMatch(/^Bearer access-/)
  })

  it('drops Cookie, Authorization, Host, Forwarded and client X-Forwarded-* headers', async () => {
    const { signIn, request, calls } = bffHarness()
    const { sessionCookie } = await signIn()

    await request('/api/me', {
      headers: sameOrigin({
        cookie: `${sessionCookie}; other=1`,
        authorization: 'Bearer forged',
        forwarded: 'for=1.2.3.4;host=evil.example',
        'x-forwarded-for': '1.2.3.4',
        'x-forwarded-host': 'evil.example',
        'x-forwarded-proto': 'http',
        'x-real-ip': '1.2.3.4',
        'x-custom': 'nope',
        accept: 'application/json',
      }),
    })

    const headers = calls[0]!.headers
    expect(headers.get('cookie')).toBeNull()
    expect(headers.get('authorization')).toMatch(/^Bearer access-/)
    expect(headers.get('forwarded')).toBeNull()
    expect(headers.get('x-real-ip')).toBeNull()
    expect(headers.get('x-custom')).toBeNull()
    expect(headers.get('x-printx-request')).toBeNull()
    expect(headers.get('x-forwarded-host')).toBe(new URL(appOrigin).host)
    expect(headers.get('x-forwarded-proto')).toBe('https')
    expect(headers.get('x-forwarded-for')).not.toBe('1.2.3.4')
    expect(headers.get('accept')).toBe('application/json')
  })

  it('streams a request body through', async () => {
    const { request, calls } = bffHarness()

    await request('/api/models', {
      method: 'POST',
      headers: sameOrigin({ 'content-type': 'application/json' }),
      body: JSON.stringify({ name: 'Benchy' }),
    })

    expect(calls[0]!.method).toBe('POST')
    expect(calls[0]!.body).toBe('{"name":"Benchy"}')
    expect(calls[0]!.headers.get('content-type')).toBe('application/json')
  })

  it('drops Set-Cookie, CORS and hop-by-hop headers from the response', async () => {
    const { request } = bffHarness(
      () =>
        new Response('{}', {
          status: 201,
          headers: {
            'content-type': 'application/json',
            'set-cookie': 'tracking=1',
            'access-control-allow-origin': '*',
            connection: 'keep-alive',
            location: '/api/models/1',
          },
        }),
    )

    const response = await request('/api/models', { method: 'POST', headers: sameOrigin() })

    expect(response.status).toBe(201)
    expect(response.headers.get('set-cookie')).toBeNull()
    expect(response.headers.get('access-control-allow-origin')).toBeNull()
    expect(response.headers.get('location')).toBe('/api/models/1')
  })

  it('passes upstream errors through unchanged', async () => {
    const { request } = bffHarness(() =>
      Response.json({ status: 404, title: 'Not Found' }, { status: 404 }),
    )

    const response = await request('/api/models/9', { headers: sameOrigin() })

    expect(response.status).toBe(404)
    expect(await response.json()).toEqual({ status: 404, title: 'Not Found' })
  })

  it('refuses a path outside /api/ with 400 and calls nothing', async () => {
    const { request, calls } = bffHarness()

    const response = await request('/api/a%2f..%2fadmin', { headers: sameOrigin() })

    expect(response.status).toBe(400)
    expect(calls).toHaveLength(0)
  })

  it.each([
    ['GET without X-PrintX-Request', 'GET', {}],
    ['POST without X-PrintX-Request', 'POST', { origin: appOrigin }],
    [
      'POST from another origin',
      'POST',
      { 'x-printx-request': '1', origin: 'https://evil.example' },
    ],
    ['POST with no origin signal', 'POST', { 'x-printx-request': '1' }],
  ])('refuses a %s with 403 before reading the session', async (_, method, headers) => {
    const { signIn, request, calls, oidc } = bffHarness()
    const { sessionCookie } = await signIn()
    oidc.refreshOutcomes.push(new OidcError('invalid_grant', 'x'))

    const response = await request('/api/models', {
      method,
      headers: { ...headers, cookie: sessionCookie },
    })

    expect(response.status).toBe(403)
    expect(calls).toHaveLength(0)
    expect(oidc.refreshCalls).toHaveLength(0)
  })

  it('answers no CORS preflight', async () => {
    const { request, calls } = bffHarness()

    const response = await request('/api/models', {
      method: 'OPTIONS',
      headers: { origin: 'https://evil.example', 'access-control-request-method': 'POST' },
    })

    expect(response.status).toBe(403)
    expect(response.headers.get('access-control-allow-origin')).toBeNull()
    expect(calls).toHaveLength(0)
  })

  it('refreshes an expired access token before forwarding', async () => {
    const { signIn, request, calls, clock, oidc } = bffHarness()
    const { sessionCookie } = await signIn()

    clock.now += 6 * 60 * 1000
    await request('/api/me', { headers: sameOrigin({ cookie: sessionCookie }) })

    expect(oidc.refreshCalls).toHaveLength(1)
    expect(calls[0]!.headers.get('authorization')).toMatch(/^Bearer access-refresh-1/)
  })

  it('answers 401 and clears the cookie when Keycloak refuses the refresh', async () => {
    const { signIn, request, calls, clock, oidc, storage } = bffHarness()
    const { sessionCookie } = await signIn()
    oidc.refreshOutcomes.push(new OidcError('invalid_grant', 'Token is not active'))

    clock.now += 6 * 60 * 1000
    const response = await request('/api/me', { headers: sameOrigin({ cookie: sessionCookie }) })

    expect(response.status).toBe(401)
    expect(setCookie(response, sessionCookieName)).toContain('Max-Age=0')
    expect(storage.map.size).toBe(0)
    expect(calls).toHaveLength(0)
  })

  it('answers 503 and keeps the session when Keycloak is unavailable', async () => {
    const { signIn, request, calls, clock, oidc, storage } = bffHarness()
    const { sessionCookie } = await signIn()
    oidc.refreshOutcomes.push(
      new OidcError('unavailable', 'down'),
      new OidcError('unavailable', 'down'),
    )

    clock.now += 6 * 60 * 1000
    const response = await request('/api/me', { headers: sameOrigin({ cookie: sessionCookie }) })

    expect(response.status).toBe(503)
    expect(storage.map.size).toBe(1)
    expect(calls).toHaveLength(0)
  })

  it('answers 502 when the API is unreachable', async () => {
    const { request, logs } = bffHarness(() => {
      throw new TypeError('fetch failed')
    })

    const response = await request('/api/models', { headers: sameOrigin() })

    expect(response.status).toBe(502)
    expect(logs).toContain('API proxy: upstream unreachable or timed out.')
  })

  it('refuses a response that declares more than the size limit', async () => {
    const { request } = bffHarness(
      () =>
        new Response('x', {
          headers: { 'content-length': String(maxResponseBytes + 1) },
        }),
    )

    const response = await request('/api/models', { headers: sameOrigin() })

    expect(response.status).toBe(502)
  })

  it('stops a streamed response that grows past the size limit', async () => {
    const chunk = new Uint8Array(1024 * 1024)
    const { request } = bffHarness(
      () =>
        new Response(
          new ReadableStream({
            pull(controller) {
              controller.enqueue(chunk)
            },
          }),
        ),
    )

    const response = await request('/api/models', { headers: sameOrigin() })

    await expect(response.arrayBuffer()).rejects.toThrow()
  })
})
