import { describe, expect, it } from 'vitest'
import { SessionConfigError } from '../utils/session-cookies'
import { resolveBffSessionSettings } from '../utils/session-startup'

function config(secret: string | undefined, insecureLocalhost = false) {
  return { appOrigin: 'http://localhost:5173', session: { secret, insecureLocalhost } }
}

describe('resolveBffSessionSettings (the startup check)', () => {
  it('refuses a missing secret', () => {
    expect(() => resolveBffSessionSettings(config(undefined), false)).toThrow(SessionConfigError)
    expect(() => resolveBffSessionSettings(config(''), false)).toThrow('NUXT_SESSION_SECRET')
  })

  it('refuses a secret of 31 characters', () => {
    expect(() => resolveBffSessionSettings(config('a'.repeat(31)), false)).toThrow(
      'at least 32 characters',
    )
  })

  it('accepts a secret of 32 characters', () => {
    const settings = resolveBffSessionSettings(config('a'.repeat(32)), false)

    expect(settings.session.password).toBe('a'.repeat(32))
  })

  it('does not put the secret in the error message', () => {
    expect(() => resolveBffSessionSettings(config('short-secret-value'), false)).not.toThrow(
      /short-secret-value/,
    )
  })

  it('refuses the insecure-localhost flag outside development', () => {
    expect(() => resolveBffSessionSettings(config('a'.repeat(32), true), false)).toThrow(
      'only in development',
    )
    expect(resolveBffSessionSettings(config('a'.repeat(32), true), true).session.secure).toBe(false)
  })
})
