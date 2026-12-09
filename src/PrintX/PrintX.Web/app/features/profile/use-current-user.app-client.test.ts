import { createPrintxApi } from '@printverse/frontend-shared/api/printx'
import { describe, expect, it, vi } from 'vitest'
import { useCurrentUser } from './use-current-user'

// The client plugins/api.client.ts provides; undefined until a test sets one.
const app = vi.hoisted(() => ({ printxApi: undefined as unknown }))
vi.mock('~/features/api/use-printx-api', () => ({ usePrintxApi: () => app.printxApi }))

describe('useCurrentUser without a client argument', () => {
  it('uses the app client from the api plugin', async () => {
    const fetch = vi.fn(async () => Response.json({ subject: 'user-1', roles: [] }))
    app.printxApi = createPrintxApi({
      baseUrl: 'http://printx.test',
      getAccessToken: async () => 'token-1',
      fetch: fetch as unknown as typeof globalThis.fetch,
    })

    const state = useCurrentUser()
    await vi.waitFor(() => expect(state.pending.value).toBe(false))

    expect(fetch).toHaveBeenCalledOnce()
    expect(state.data.value).toEqual({ subject: 'user-1', roles: [] })
  })

  it('throws instead of calling without a client when the api plugin has not run', () => {
    app.printxApi = undefined

    expect(() => useCurrentUser()).toThrow('$printxApi is missing')
  })
})
