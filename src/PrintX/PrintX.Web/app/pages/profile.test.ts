// @vitest-environment nuxt
import { mountSuspended } from '@nuxt/test-utils/runtime'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { readonly, ref } from 'vue'
import { FakeAuthClient } from '~/features/auth/fake-auth-client'
import type { CurrentUserError } from '~/features/profile/use-current-user'
import ProfilePage from './profile.vue'

const current = vi.hoisted(() => ({ auth: undefined as unknown, user: undefined as unknown }))
vi.mock('~/features/auth/use-auth', () => ({ useAuth: () => current.auth }))
vi.mock('~/features/profile/use-current-user', () => ({ useCurrentUser: () => current.user }))

function userState(state: {
  pending?: boolean
  error?: CurrentUserError
  data?: { subject: string; roles: string[] }
}) {
  const reload = vi.fn(async () => {})
  current.user = {
    pending: readonly(ref(state.pending ?? false)),
    error: readonly(ref(state.error)),
    data: readonly(ref(state.data)),
    reload,
  }
  return reload
}

let auth: FakeAuthClient

beforeEach(async () => {
  auth = new FakeAuthClient({
    session: { name: 'Ada Lovelace', subject: 'user-1', accessToken: 'token-1' },
  })
  await auth.init()
  current.auth = auth
})

describe('profile page', () => {
  it('shows a loading status while the profile loads', async () => {
    userState({ pending: true })

    const page = await mountSuspended(ProfilePage)

    expect(page.get('[role="status"]').text()).toBe('Loading your profile…')
    expect(page.find('dl').exists()).toBe(false)
  })

  it('shows the subject and roles from the API', async () => {
    userState({ data: { subject: 'user-1', roles: ['user', 'creator'] } })

    const page = await mountSuspended(ProfilePage)

    expect(page.get('h1').text()).toBe('Your profile')
    expect(page.get('.profile__subject').text()).toBe('user-1')
    expect(page.findAll('.profile__roles li').map((role) => role.text())).toEqual([
      'user',
      'creator',
    ])
  })

  it('says so when the user has no roles', async () => {
    userState({ data: { subject: 'user-1', roles: [] } })

    const page = await mountSuspended(ProfilePage)

    expect(page.get('dl').text()).toContain('No roles')
  })

  it('offers sign-in back to the profile on 401', async () => {
    userState({ error: 'unauthorized' })
    const page = await mountSuspended(ProfilePage)

    const alert = page.get('[role="alert"]')
    expect(alert.text()).toContain('Your session has ended.')
    await alert.get('button').trigger('click')

    expect(auth.signInCalls).toEqual(['/profile'])
  })

  it('offers a retry when loading fails', async () => {
    const reload = userState({ error: 'failed' })
    const page = await mountSuspended(ProfilePage)

    const alert = page.get('[role="alert"]')
    expect(alert.text()).toContain('We could not load your profile.')
    await alert.get('button').trigger('click')

    expect(reload).toHaveBeenCalledOnce()
    expect(auth.signInCalls).toEqual([])
  })
})
