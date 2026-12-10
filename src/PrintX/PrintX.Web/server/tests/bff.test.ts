import { beforeEach, describe, expect, it, vi } from 'vitest'
import { memoryStorage } from './memory-storage'

const runtimeConfig = vi.hoisted(() => ({
  appOrigin: 'http://localhost:5173',
  printxApiUrl: 'http://localhost:5280',
  oidc: { issuer: 'http://localhost:18080/realms/printverse', clientId: 'printx-web' },
  session: { secret: 'a-test-only-seal-password-of-40-chars!!!', insecureLocalhost: false },
}))

vi.mock('nitropack/runtime', () => ({
  useRuntimeConfig: () => runtimeConfig,
  useStorage: () => memoryStorage(),
}))

// useBff keeps its result per module instance, so each test loads a fresh copy.
async function freshUseBff() {
  vi.resetModules()
  return (await import('../utils/bff')).useBff
}

describe('useBff', () => {
  beforeEach(() => {
    runtimeConfig.session.insecureLocalhost = false
  })

  it('refuses the insecure localhost flag outside development, even on http://localhost', async () => {
    runtimeConfig.session.insecureLocalhost = true
    const useBff = await freshUseBff()

    expect(import.meta.dev).toBeFalsy()
    expect(() => useBff()).toThrow(/NUXT_SESSION_INSECURE_LOCALHOST is allowed only in development/)
  })

  it('builds Secure __Host-Http- cookies without the flag', async () => {
    const useBff = await freshUseBff()

    expect(useBff().settings.session.name).toBe('__Host-Http-printx_session')
  })
})
