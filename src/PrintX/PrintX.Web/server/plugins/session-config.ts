import { defineNitroPlugin, useRuntimeConfig } from 'nitropack/runtime'
import { resolveBffSessionSettings } from '../utils/session-startup'

// Fails the server at startup when NUXT_SESSION_SECRET is missing or under 32 characters (or
// the origin is invalid), not on the first /auth request. The message names the setting only.
export default defineNitroPlugin(() => {
  resolveBffSessionSettings(useRuntimeConfig(), import.meta.dev)
})
