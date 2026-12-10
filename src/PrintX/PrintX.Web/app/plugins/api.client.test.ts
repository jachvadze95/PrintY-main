// @vitest-environment nuxt
import { getCurrentUser } from '@printverse/frontend-shared/api/printx'
import { useNuxtApp } from '#imports'
import { afterEach, describe, expect, it, vi } from 'vitest'

function stubFetch(status = 200) {
  const requests: Request[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn(async (request: Request) => {
      requests.push(request)
      return Response.json({ subject: 'user-1', roles: [] }, { status })
    }),
  )
  return requests
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('api plugin', () => {
  it('calls /api on the page origin with the CSRF header and no token', async () => {
    const requests = stubFetch()

    await getCurrentUser({ client: useNuxtApp().$printxApi })

    expect(new URL(requests[0]!.url).origin).toBe(window.location.origin)
    expect(new URL(requests[0]!.url).pathname).toBe('/api/v1/me')
    expect(requests[0]!.headers.get('X-PrintX-Request')).toBe('1')
    expect(requests[0]!.headers.has('Authorization')).toBe(false)
  })

  it('treats a 401 as signed out', async () => {
    const nuxtApp = useNuxtApp()
    stubFetch(401)
    const handle = vi.spyOn(nuxtApp.$auth, 'handleUnauthorized').mockResolvedValue()

    await getCurrentUser({ client: nuxtApp.$printxApi })

    expect(handle).toHaveBeenCalledOnce()
  })

  it('keeps the session on a 503', async () => {
    const nuxtApp = useNuxtApp()
    stubFetch(503)
    const handle = vi.spyOn(nuxtApp.$auth, 'handleUnauthorized').mockResolvedValue()

    await getCurrentUser({ client: nuxtApp.$printxApi })

    expect(handle).not.toHaveBeenCalled()
  })
})
