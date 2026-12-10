import type { KeyValueStorage } from '../utils/session-store'

/** Map-backed stand-in for Nitro storage; values are cloned like a real store would. */
export function memoryStorage(): KeyValueStorage & { map: Map<string, unknown> } {
  const map = new Map<string, unknown>()
  return {
    map,
    getItem: async <T>(key: string) => (map.has(key) ? (structuredClone(map.get(key)) as T) : null),
    setItem: async (key, value) => {
      map.set(key, structuredClone(value))
    },
    removeItem: async (key) => {
      map.delete(key)
    },
    getKeys: async () => [...map.keys()],
  }
}
