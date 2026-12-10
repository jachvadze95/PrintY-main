// @vitest-environment nuxt
import { mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent, h } from 'vue'
import { describe, expect, it } from 'vitest'
import { FakeAuthClient } from './fake-auth-client'
import { authKey, useAuth } from './use-auth'

describe('useAuth', () => {
  it('returns the client the auth plugin provides, signed out without a session', () => {
    const auth = useAuth()

    expect(auth.state.status).toBe('signedOut')
  })

  it('prefers a client provided to the component tree', async () => {
    const fake = new FakeAuthClient()
    let found: unknown
    const Probe = defineComponent({
      setup() {
        found = useAuth()
        return () => h('div')
      },
    })

    await mountSuspended(Probe, { global: { provide: { [authKey as symbol]: fake } } })

    expect(found).toBe(fake)
  })
})
