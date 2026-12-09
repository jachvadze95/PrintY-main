// @vitest-environment nuxt
import { getCurrentUser } from '@printverse/frontend-shared/api/printx'
import { useNuxtApp } from '#imports'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { FakeAuthClient } from '~/features/auth/fake-auth-client'

const current = vi.hoisted(() => ({ auth: undefined as unknown }))
vi.mock('~/features/auth/use-auth', () => ({ useAuth: () => current.auth }))

function stubFetch() {
  const requests: Request[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn(async (request: Request) => {
      requests.push(request)
      return Response.json({ subject: 'user-1', roles: [] })
    }),
  )
  return requests
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('api plugin', () => {
  it('calls /api on the page origin with the signed-in user token', async () => {
    const auth = new FakeAuthClient({
      session: { name: 'Ada', subject: 'user-1', accessToken: 'token-1' },
    })
    await auth.init()
    current.auth = auth
    const requests = stubFetch()

    await getCurrentUser({ client: useNuxtApp().$printxApi })

    expect(new URL(requests[0]!.url).origin).toBe(window.location.origin)
    expect(new URL(requests[0]!.url).pathname).toBe('/api/v1/me')
    expect(requests[0]!.headers.get('Authorization')).toBe('Bearer token-1')
  })

  it('sends no token when signed out', async () => {
    const auth = new FakeAuthClient()
    await auth.init()
    current.auth = auth
    const requests = stubFetch()

    await getCurrentUser({ client: useNuxtApp().$printxApi })

    expect(requests[0]!.headers.has('Authorization')).toBe(false)
  })
})
