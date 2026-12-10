import { createPrintxApi, getCurrentUser } from '@printverse/frontend-shared/api/printx'
import { describe, expect, it } from 'vitest'
import { FakeAuthClient } from './fake-auth-client'
import { endSessionOnUnauthorized } from './session-expiry'

const session = { name: 'Ada', subject: 'user-1' }

async function callMe(status: number) {
  const auth = new FakeAuthClient({ session })
  await auth.init()
  const client = createPrintxApi({
    baseUrl: 'http://printx.test',
    fetch: (async () =>
      new Response(JSON.stringify({ status }), {
        status,
        headers: { 'Content-Type': 'application/problem+json' },
      })) as unknown as typeof globalThis.fetch,
  })
  endSessionOnUnauthorized(
    client,
    () => auth,
    () => '/profile?tab=1',
  )
  const result = await getCurrentUser({ client })
  return { auth, result }
}

describe('endSessionOnUnauthorized', () => {
  it('treats a 401 as signed out and sends the user to sign in with the current path', async () => {
    const { auth, result } = await callMe(401)

    expect(auth.state.status).toBe('signedOut')
    expect(auth.unauthorizedCalls).toEqual(['/profile?tab=1'])
    expect(result.response?.status).toBe(401)
  })

  it('keeps the session on a 503 so the page shows its error state', async () => {
    const { auth, result } = await callMe(503)

    expect(auth.state.status).toBe('signedIn')
    expect(auth.unauthorizedCalls).toEqual([])
    expect(result.response?.status).toBe(503)
  })
})
