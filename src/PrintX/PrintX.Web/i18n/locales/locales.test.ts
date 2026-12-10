import { describe, expect, it } from 'vitest'
import { readFileSync } from 'node:fs'

// Read as text: the i18n build plugin would compile imported JSON into message ASTs.
const load = (file: string): object =>
  JSON.parse(readFileSync(new URL(file, import.meta.url), 'utf8'))
const en = load('./en.json')
const ka = load('./ka.json')

function keys(node: object, prefix = ''): string[] {
  return Object.entries(node).flatMap(([key, value]) =>
    typeof value === 'object' && value !== null
      ? keys(value, `${prefix}${key}.`)
      : [`${prefix}${key}`],
  )
}

describe('locales', () => {
  it('translate every English key into Georgian and nothing else', () => {
    expect(keys(ka).sort()).toEqual(keys(en).sort())
  })
})
