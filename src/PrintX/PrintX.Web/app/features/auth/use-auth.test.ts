// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { useAuth } from './use-auth'

// keycloak-js is replaced by test/no-keycloak.setup.ts, which finds no session.
describe('useAuth', () => {
  it('returns the client the browser plugin provides, signed out after the check', async () => {
    const auth = useAuth()

    await auth.init()

    expect(auth.state.status).toBe('signedOut')
    await expect(auth.getAccessToken()).resolves.toBeUndefined()
  })
})
