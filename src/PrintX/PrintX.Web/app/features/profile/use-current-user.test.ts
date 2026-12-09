// @vitest-environment nuxt
import { createPrintxApi } from '@printverse/frontend-shared/api/printx'
import { describe, expect, it, vi } from 'vitest'
import { useCurrentUser } from './use-current-user'

const me = { subject: 'user-1', roles: ['user'] }

function clientAnswering(...responses: (() => Response)[]) {
  const fetch = vi.fn(async () => {
    const next = responses.shift()
    if (!next) throw new Error('no more responses')
    return next()
  })
  const client = createPrintxApi({
    baseUrl: 'http://printx.test',
    getAccessToken: async () => 'token-1',
    fetch: fetch as unknown as typeof globalThis.fetch,
  })
  return { client, fetch }
}

const json = (status: number, body: unknown) => () =>
  new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })

async function settled(state: ReturnType<typeof useCurrentUser>) {
  await vi.waitFor(() => expect(state.pending.value).toBe(false))
  return state
}

describe('useCurrentUser', () => {
  it('is pending until the API answers, then exposes the subject and roles', async () => {
    const { client } = clientAnswering(json(200, me))

    const state = useCurrentUser(client)

    expect(state.pending.value).toBe(true)
    await settled(state)
    expect(state.data.value).toEqual(me)
    expect(state.error.value).toBeUndefined()
  })

  it('reports unauthorized on 401', async () => {
    const { client } = clientAnswering(json(401, { status: 401 }))

    const state = await settled(useCurrentUser(client))

    expect(state.error.value).toBe('unauthorized')
    expect(state.data.value).toBeUndefined()
  })

  it('reports a failure on a server error', async () => {
    const { client } = clientAnswering(json(500, { status: 500 }))

    const state = await settled(useCurrentUser(client))

    expect(state.error.value).toBe('failed')
  })

  it('reports a failure when the network is down', async () => {
    const { client } = clientAnswering(() => {
      throw new TypeError('Failed to fetch')
    })

    const state = await settled(useCurrentUser(client))

    expect(state.error.value).toBe('failed')
  })

  it('clears the error when a reload succeeds', async () => {
    const { client, fetch } = clientAnswering(json(500, {}), json(200, me))
    const state = await settled(useCurrentUser(client))

    await state.reload()

    expect(fetch).toHaveBeenCalledTimes(2)
    expect(state.error.value).toBeUndefined()
    expect(state.data.value).toEqual(me)
  })
})
