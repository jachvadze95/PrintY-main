import { describe, expect, it } from 'vitest'
import { FakeAuthClient } from './fake-auth-client'

const session = { name: 'Ada Lovelace', subject: 'user-1' }

describe('FakeAuthClient', () => {
  it('is unknown before init', () => {
    const auth = new FakeAuthClient({ session })

    expect(auth.state.status).toBe('unknown')
  })

  it('is signed out without a session', async () => {
    const auth = new FakeAuthClient()

    await auth.init()

    expect(auth.state.status).toBe('signedOut')
  })

  it('restores the session with name and subject', async () => {
    const auth = new FakeAuthClient({ session })

    await auth.init()

    expect(auth.state).toMatchObject({
      status: 'signedIn',
      name: 'Ada Lovelace',
      subject: 'user-1',
    })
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

  it('becomes signed out and records the path on a 401', async () => {
    const auth = new FakeAuthClient({ session })
    await auth.init()

    await auth.handleUnauthorized('/profile')

    expect(auth.unauthorizedCalls).toEqual(['/profile'])
    expect(auth.state.status).toBe('signedOut')
  })
})
