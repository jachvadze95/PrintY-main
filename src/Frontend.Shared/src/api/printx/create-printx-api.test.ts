import { describe, expect, it, vi } from 'vitest'
import { createPrintxApi, getCurrentUser } from './create-printx-api'

const baseUrl = 'http://printx.test'

function fakeFetch(status: number, body: unknown) {
  const requests: Request[] = []
  const fetch = vi.fn(async (request: Request) => {
    requests.push(request)
    return new Response(JSON.stringify(body), {
      status,
      headers: { 'Content-Type': status < 400 ? 'application/json' : 'application/problem+json' },
    })
  })
  return { fetch: fetch as unknown as typeof globalThis.fetch, requests }
}

const me = { subject: 'user-1', roles: ['user', 'creator'] }

describe('createPrintxApi', () => {
  it('calls GET /api/v1/me with the bearer token and returns the typed body', async () => {
    const { fetch, requests } = fakeFetch(200, me)
    const client = createPrintxApi({ baseUrl, getAccessToken: async () => 'token-1', fetch })

    const result = await getCurrentUser({ client })

    expect(result.data).toEqual(me)
    expect(requests).toHaveLength(1)
    expect(requests[0]!.method).toBe('GET')
    expect(requests[0]!.url).toBe('http://printx.test/api/v1/me')
    expect(requests[0]!.headers.get('Authorization')).toBe('Bearer token-1')
  })

  it('sends the given headers and no Authorization header without a token source', async () => {
    const { fetch, requests } = fakeFetch(200, me)
    const client = createPrintxApi({ baseUrl, headers: { 'X-PrintX-Request': '1' }, fetch })

    await getCurrentUser({ client })

    expect(requests[0]!.headers.get('X-PrintX-Request')).toBe('1')
    expect(requests[0]!.headers.has('Authorization')).toBe(false)
  })

  it('asks for a fresh token on every secured call and never caches it', async () => {
    const { fetch, requests } = fakeFetch(200, me)
    const tokens = ['token-1', 'token-2']
    const client = createPrintxApi({ baseUrl, getAccessToken: async () => tokens.shift(), fetch })

    await getCurrentUser({ client })
    await getCurrentUser({ client })

    expect(requests.map((request) => request.headers.get('Authorization'))).toEqual([
      'Bearer token-1',
      'Bearer token-2',
    ])
  })

  it('sends no Authorization header when signed out', async () => {
    const { fetch, requests } = fakeFetch(401, { status: 401, title: 'Unauthorized' })
    const client = createPrintxApi({ baseUrl, getAccessToken: async () => undefined, fetch })

    const result = await getCurrentUser({ client })

    expect(requests[0]!.headers.has('Authorization')).toBe(false)
    expect(result.data).toBeUndefined()
    expect(result.response?.status).toBe(401)
    expect(result.error).toEqual({ status: 401, title: 'Unauthorized' })
  })

  it('does not ask for a token for an operation without a security requirement', async () => {
    const { fetch, requests } = fakeFetch(200, {})
    const getAccessToken = vi.fn(async () => 'token-1')
    const client = createPrintxApi({ baseUrl, getAccessToken, fetch })

    await client.get({ url: '/api/v1/public' })

    expect(getAccessToken).not.toHaveBeenCalled()
    expect(requests[0]!.headers.has('Authorization')).toBe(false)
  })

  it('keeps clients apart: each uses its own token source', async () => {
    const { fetch, requests } = fakeFetch(200, me)
    const alice = createPrintxApi({ baseUrl, getAccessToken: async () => 'alice', fetch })
    const bob = createPrintxApi({ baseUrl, getAccessToken: async () => 'bob', fetch })

    await getCurrentUser({ client: alice })
    await getCurrentUser({ client: bob })

    expect(requests.map((request) => request.headers.get('Authorization'))).toEqual([
      'Bearer alice',
      'Bearer bob',
    ])
  })

  it('makes { client } required by the SDK functions, so no call falls back to a global client', () => {
    // Type check (vue-tsc): calling without a client does not compile.
    // @ts-expect-error -- the generated SDK requires options.client (openapi-ts.config.ts)
    const withoutClient = () => getCurrentUser()

    expect(withoutClient).toThrow(TypeError)
  })
})
