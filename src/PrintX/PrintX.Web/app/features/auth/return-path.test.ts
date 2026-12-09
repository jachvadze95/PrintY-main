import { describe, expect, it } from 'vitest'
import { safeReturnPath } from './return-path'

describe('safeReturnPath', () => {
  it.each(['/profile', '/profile?tab=orders', '/models/42#files'])('keeps %s', (path) => {
    expect(safeReturnPath(path)).toBe(path)
  })

  it.each([
    undefined,
    '',
    'profile',
    '//evil.example',
    '//evil.example/profile',
    'https://evil.example',
    String.raw`/\evil.example`,
    String.raw`\\evil.example`,
    '/\t/evil.example',
    '/\n/evil.example',
    'javascript:alert(1)',
  ])('turns %j into /', (path) => {
    expect(safeReturnPath(path)).toBe('/')
  })
})
