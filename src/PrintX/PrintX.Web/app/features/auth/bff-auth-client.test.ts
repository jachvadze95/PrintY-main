import { ref } from 'vue'
import { describe, expect, it, vi } from 'vitest'
import type { AuthState } from './auth-client'
import { BffAuthClient, type BffFetch } from './bff-auth-client'

function setup(answers: Record<string, unknown | Error>) {
  const state = ref<AuthState>({ status: 'unknown' })
  const calls: { url: string; options?: Parameters<BffFetch>[1] }[] = []
  const fetch = vi.fn(async (url: string, options?: Parameters<BffFetch>[1]) => {
    calls.push({ url, options })
    const answer = answers[url]
    if (answer instanceof Error) {
      throw answer
    }
    return answer
  }) as unknown as BffFetch
  const navigate = vi.fn(async (_url: string) => {})
  vi.spyOn(console, 'error').mockImplementation(() => {})
  return { auth: new BffAuthClient({ state, fetch, navigate }), state, calls, navigate }
}

const signedIn = { status: 'signedIn', name: 'Ada', subject: 'user-1' }

describe('BffAuthClient', () => {
  it('reads the session from /auth/session', async () => {
    const { auth, calls } = setup({ '/auth/session': signedIn })

    await auth.init()

    expect(auth.state).toEqual({ status: 'signedIn', name: 'Ada', subject: 'user-1' })
    expect(calls.map((call) => call.url)).toEqual(['/auth/session'])
  })

  it('is signed out when the server has no session', async () => {
    const { auth } = setup({ '/auth/session': { status: 'signedOut' } })

    await auth.init()

    expect(auth.state.status).toBe('signedOut')
  })

  it('is signed out when the session check fails', async () => {
    const { auth } = setup({ '/auth/session': new Error('down') })

    await auth.init()

    expect(auth.state.status).toBe('signedOut')
  })

  it('does not ask again when the server already resolved the state', async () => {
    const { auth, state, calls } = setup({})
    state.value = { status: 'signedIn', name: 'Ada', subject: 'user-1' }

    await auth.init()

    expect(calls).toEqual([])
  })

  it('asks once for concurrent init calls', async () => {
    const { auth, calls } = setup({ '/auth/session': signedIn })

    await Promise.all([auth.init(), auth.init()])

    expect(calls).toHaveLength(1)
  })

  it('signs in by navigating to the BFF route with a safe return path', async () => {
    const { auth, navigate } = setup({})

    await auth.signIn('/profile?tab=1')
    await auth.signIn('https://evil.example/')

    expect(navigate.mock.calls).toEqual([
      ['/auth/login?returnTo=%2Fprofile%3Ftab%3D1'],
      ['/auth/login?returnTo=%2F'],
    ])
  })

  it('signs out with the CSRF header, then goes to the end-session URL', async () => {
    const { auth, state, calls, navigate } = setup({
      '/auth/logout': { logoutUrl: 'https://id.example/logout?x=1' },
    })
    state.value = { status: 'signedIn', name: 'Ada', subject: 'user-1' }

    await auth.signOut()

    expect(calls[0]).toEqual({
      url: '/auth/logout',
      options: { method: 'POST', headers: { 'X-PrintX-Request': '1' } },
    })
    expect(auth.state.status).toBe('signedOut')
    expect(navigate).toHaveBeenCalledWith('https://id.example/logout?x=1')
  })

  it('stays signed in when sign-out fails', async () => {
    const { auth, state, navigate } = setup({ '/auth/logout': new Error('403') })
    state.value = { status: 'signedIn', name: 'Ada', subject: 'user-1' }

    await auth.signOut()

    expect(auth.state.status).toBe('signedIn')
    expect(navigate).not.toHaveBeenCalled()
  })

  it('becomes signed out and starts sign-in once on 401s', async () => {
    const { auth, state, navigate } = setup({})
    state.value = { status: 'signedIn', name: 'Ada', subject: 'user-1' }

    await auth.handleUnauthorized('/profile')
    await auth.handleUnauthorized('/profile')

    expect(auth.state.status).toBe('signedOut')
    expect(navigate.mock.calls).toEqual([['/auth/login?returnTo=%2Fprofile']])
  })

  it('keeps no token in the state', async () => {
    const { auth } = setup({ '/auth/session': { ...signedIn, accessToken: 'must-not-leak' } })

    await auth.init()

    expect(JSON.stringify(auth.state)).not.toContain('must-not-leak')
  })
})
