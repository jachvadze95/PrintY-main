// @vitest-environment happy-dom
// @vitest-environment-options {"url": "http://localhost:5173/profile"}
import { describe, expect, it, vi } from 'vitest'
import { createPrintxApi, getCurrentUser } from './create-printx-api'

describe('createPrintxApi in the browser', () => {
  it("calls the page's own origin when baseUrl is ''", async () => {
    const fetch = vi.fn(async (request: Request) => {
      expect(request.url).toBe('http://localhost:5173/api/v1/me')
      return Response.json({ subject: 'user-1', roles: [] })
    })
    const client = createPrintxApi({
      baseUrl: '',
      getAccessToken: async () => 'token-1',
      fetch: fetch as unknown as typeof globalThis.fetch,
    })

    const result = await getCurrentUser({ client })

    expect(fetch).toHaveBeenCalledOnce()
    expect(result.data).toEqual({ subject: 'user-1', roles: [] })
  })
})
