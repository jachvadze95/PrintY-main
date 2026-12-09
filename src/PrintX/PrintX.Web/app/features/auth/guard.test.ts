import { describe, expect, it } from 'vitest'
import { FakeAuthClient } from './fake-auth-client'
import { requireSignedIn } from './guard'

const session = { name: 'Ada Lovelace', subject: 'user-1', accessToken: 'token-1' }

describe('requireSignedIn', () => {
  it('starts sign-in with the requested path when signed out', async () => {
    const auth = new FakeAuthClient()

    const result = await requireSignedIn('/profile?tab=orders', auth)

    expect(result).toBe('signingIn')
    expect(auth.signInCalls).toEqual(['/profile?tab=orders'])
  })

  it('allows a signed-in user without starting sign-in', async () => {
    const auth = new FakeAuthClient({ session })

    const result = await requireSignedIn('/profile', auth)

    expect(result).toBe('allow')
    expect(auth.signInCalls).toEqual([])
  })

  it('waits for the session check before deciding', async () => {
    const auth = new FakeAuthClient({ session })
    expect(auth.state.status).toBe('unknown')

    const result = await requireSignedIn('/profile', auth)

    expect(result).toBe('allow')
  })
})
