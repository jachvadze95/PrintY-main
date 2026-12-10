import { describe, expect, it } from 'vitest'
import { FakeAuthClient } from './fake-auth-client'
import { requireSignedIn } from './guard'

const session = { name: 'Ada Lovelace', subject: 'user-1' }

describe('requireSignedIn', () => {
  it('redirects a signed-out user to the BFF sign-in route with the requested path', async () => {
    const auth = new FakeAuthClient()

    const result = await requireSignedIn('/profile?tab=orders', auth)

    expect(result).toEqual({
      allow: false,
      redirectTo: '/auth/login?returnTo=%2Fprofile%3Ftab%3Dorders',
    })
  })

  it('allows a signed-in user', async () => {
    const auth = new FakeAuthClient({ session })

    const result = await requireSignedIn('/profile', auth)

    expect(result).toEqual({ allow: true })
  })

  it('waits for the session check before deciding', async () => {
    const auth = new FakeAuthClient({ session })
    expect(auth.state.status).toBe('unknown')

    const result = await requireSignedIn('/profile', auth)

    expect(result.allow).toBe(true)
  })

  it('never sends the user to a return path off this site', async () => {
    const result = await requireSignedIn('//evil.example/x', new FakeAuthClient())

    expect(result).toEqual({ allow: false, redirectTo: '/auth/login?returnTo=%2F' })
  })
})
