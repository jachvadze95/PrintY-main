// @vitest-environment nuxt
import { mountSuspended } from '@nuxt/test-utils/runtime'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { FakeAuthClient } from '~/features/auth/fake-auth-client'
import AppHeader from './AppHeader.vue'

const current = vi.hoisted(() => ({ auth: undefined as unknown }))
vi.mock('~/features/auth/use-auth', () => ({ useAuth: () => current.auth }))

const session = { name: 'Ada Lovelace', subject: 'user-1', accessToken: 'token-1' }

async function mountWith(auth: FakeAuthClient) {
  await auth.init()
  current.auth = auth
  return mountSuspended(AppHeader, { route: '/?page=2' })
}

beforeEach(() => {
  current.auth = new FakeAuthClient()
})

describe('AppHeader', () => {
  it('links home with a translated accessible name', async () => {
    const header = await mountWith(new FakeAuthClient())

    const home = header.get('a[href="/"]')

    expect(home.attributes('aria-label')).toBe('PrintX home')
    expect(home.text()).toBe('PrintX')
  })

  it('labels the main navigation', async () => {
    const header = await mountWith(new FakeAuthClient())

    expect(header.get('nav').attributes('aria-label')).toBe('Main')
  })

  it('offers a labelled, keyboard-reachable sign-in button when signed out', async () => {
    const header = await mountWith(new FakeAuthClient())

    const button = header.get('nav button')

    expect(button.text()).toBe('Sign in')
    expect(button.attributes('type')).toBe('button')
    expect(button.attributes('tabindex')).toBeUndefined()
  })

  it('signs in back to the current page', async () => {
    const auth = new FakeAuthClient()
    const header = await mountWith(auth)

    await header.get('nav button').trigger('click')

    expect(auth.signInCalls).toEqual(['/?page=2'])
  })

  it('shows the name and a labelled sign-out button when signed in', async () => {
    const header = await mountWith(new FakeAuthClient({ session }))

    const button = header.get('nav button')

    expect(header.get('nav a[href="/profile"]').text()).toBe('Ada Lovelace')
    expect(button.text()).toBe('Sign out')
    expect(button.attributes('tabindex')).toBeUndefined()
  })

  it('signs out through the auth client', async () => {
    const auth = new FakeAuthClient({ session })
    const header = await mountWith(auth)

    await header.get('nav button').trigger('click')

    expect(auth.signOutCalls).toBe(1)
  })

  it('shows no sign-in controls before the session check settles', async () => {
    current.auth = new FakeAuthClient({ session })
    const header = await mountSuspended(AppHeader)

    expect(header.find('nav button').exists()).toBe(false)
  })
})
