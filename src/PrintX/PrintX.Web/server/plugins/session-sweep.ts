import { defineNitroPlugin } from 'nitropack/runtime'
import { useBff } from '../utils/bff'

const sweepEveryMs = 10 * 60 * 1000

// Removes expired sessions from the in-memory store every 10 minutes. Startup already fails on
// a bad session config (session-config.ts); a config error here is logged once, not swallowed.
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
