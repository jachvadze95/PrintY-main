import { describe, expect, it } from 'vitest'
import { FakeAuthClient } from './fake-auth-client'

const session = { name: 'Ada Lovelace', subject: 'user-1', accessToken: 'token-1' }

describe('FakeAuthClient', () => {
  it('is unknown before init', () => {
    const auth = new FakeAuthClient({ session })

    expect(auth.state.status).toBe('unknown')
  })

  it('is signed out without a session', async () => {
    const auth = new FakeAuthClient()

    await auth.init()

    expect(auth.state.status).toBe('signedOut')
    await expect(auth.getAccessToken()).resolves.toBeUndefined()
  })

  it('restores the session with name and token', async () => {
    const auth = new FakeAuthClient({ session })

    await auth.init()

    expect(auth.state).toMatchObject({
      status: 'signedIn',
      name: 'Ada Lovelace',
      subject: 'user-1',
    })
    await expect(auth.getAccessToken()).resolves.toBe('token-1')
  })

  it('signs out when the refresh fails', async () => {
    const auth = new FakeAuthClient({ session, refreshFails: true })
    await auth.init()

    const token = await auth.getAccessToken()

    expect(token).toBeUndefined()
    expect(auth.state).toEqual({ status: 'signedOut', name: undefined, subject: undefined })
  })

  it('records the return path of a sign-in', async () => {
    const auth = new FakeAuthClient()

    await auth.signIn('/profile')

    expect(auth.signInCalls).toEqual(['/profile'])
  })

  it('clears the session on sign-out', async () => {
    const auth = new FakeAuthClient({ session })
    await auth.init()

    await auth.signOut()

    expect(auth.signOutCalls).toBe(1)
    expect(auth.state.status).toBe('signedOut')
  })
})
