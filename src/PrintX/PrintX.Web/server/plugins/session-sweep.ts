import { defineNitroPlugin } from 'nitropack/runtime'
import { useBff } from '../utils/bff'

const sweepEveryMs = 10 * 60 * 1000

// Removes expired sessions from the in-memory store every 10 minutes.
export default defineNitroPlugin(() => {
  const timer = setInterval(() => {
    let bff
    try {
      bff = useBff()
    } catch {
      return // not configured (yet): nothing has been stored either
    }
    bff.store.sweep().catch(() => bff.log('Session sweep failed.'))
  }, sweepEveryMs)
  timer.unref?.()
})
