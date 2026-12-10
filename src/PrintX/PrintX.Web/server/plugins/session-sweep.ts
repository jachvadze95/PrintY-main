import { defineNitroPlugin } from 'nitropack/runtime'
import { useBff } from '../utils/bff'

const sweepEveryMs = 10 * 60 * 1000

// Removes expired sessions from the in-memory store every 10 minutes. A config error (for
// example a short NUXT_SESSION_SECRET) is logged once rather than swallowed; part 3 of #152
// makes startup itself fail on it.
export default defineNitroPlugin(() => {
  let configErrorLogged = false
  const timer = setInterval(() => {
    let bff
    try {
      bff = useBff()
    } catch (error) {
      if (!configErrorLogged) {
        configErrorLogged = true
        const reason = error instanceof Error ? error.message : 'unknown error'
        console.error(`[bff] Session sweep skipped, the BFF is not configured: ${reason}`)
      }
      return
    }
    bff.store.sweep().catch(() => bff.log('Session sweep failed.'))
  }, sweepEveryMs)
  timer.unref?.()
})
