import { defineNitroPlugin } from 'nitropack/runtime'
import { useBff } from '../utils/bff'

const sweepEveryMs = 10 * 60 * 1000

// Removes expired sessions from the in-memory store every 10 minutes. A bad session config
// already fails startup (session-config.ts), so there is no config-error handling here.
export default defineNitroPlugin(() => {
  const timer = setInterval(() => {
    const bff = useBff()
    bff.store.sweep().catch(() => bff.log('Session sweep failed.'))
  }, sweepEveryMs)
  timer.unref?.()
})
