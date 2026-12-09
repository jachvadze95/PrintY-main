import { vi } from 'vitest'

// Tests never reach a real Keycloak (no network). The Nuxt test environment runs
// plugins/auth.client.ts, so keycloak-js is swapped for a stand-in that finds no session.
vi.mock('keycloak-js', () => ({
  default: class {
    authenticated = false
    init = async () => false
    login = async () => {}
    logout = async () => {}
    updateToken = async () => false
    clearToken = async () => {}
  },
}))
