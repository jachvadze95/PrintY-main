// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { usePrintxApi } from './use-printx-api'

describe('usePrintxApi', () => {
  it('returns the client the browser api plugin provides', () => {
    const client = usePrintxApi()

    expect(client).toBeDefined()
    expect(typeof client!.get).toBe('function')
  })
})
