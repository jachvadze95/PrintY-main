import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { repoRoot } from './repo-paths'

// tokens.json is the source of truth and nothing generates tokens.css from it, so this test
// is what keeps the two in sync (docs/design/README.md).

type TokenTree = { [key: string]: string | number | TokenTree }

const json = JSON.parse(
  readFileSync(join(repoRoot, 'docs/design/tokens.json'), 'utf8'),
) as TokenTree
const css = readFileSync(join(repoRoot, 'docs/design/tokens.css'), 'utf8').replace(
  /\/\*[\s\S]*?\*\//g,
  '',
)

// JSON group path -> CSS custom property prefix. A new group in tokens.json fails the test
// until it is mapped here.
const prefixes: Record<string, string> = {
  'font.family': '--font-',
  'font.size': '--text-',
  'font.weight': '--font-weight-',
  'font.line-height': '--leading-',
  'font.letter-spacing': '--tracking-',
  space: '--space-',
  radius: '--radius-',
  size: '--size-',
  motion: '--motion-',
}

function flatten(tree: TokenTree, path: string[] = []): [string[], string][] {
  return Object.entries(tree)
    .filter(([key]) => !key.startsWith('$'))
    .flatMap(([key, value]) =>
      typeof value === 'object'
        ? flatten(value, [...path, key])
        : [[[...path, key], String(value)]],
    )
}

function toProperty(path: string[]): string {
  const name = path.at(-1)!
  const group = path.slice(0, -1).join('.')
  const prefix = prefixes[group]
  if (!prefix) throw new Error(`tokens.json group '${group}' has no CSS prefix in tokens.test.ts`)
  return prefix + name
}

/** Custom properties declared directly inside the block that opens right after `opener`. */
function block(opener: string, source = css): Map<string, string> {
  const start = source.indexOf(opener)
  if (start < 0) throw new Error(`tokens.css has no '${opener}' block`)
  const open = source.indexOf('{', start + opener.length - 1)
  let depth = 0
  let end = open
  for (; end < source.length; end++) {
    if (source[end] === '{') depth++
    if (source[end] === '}' && --depth === 0) break
  }
  const body = source.slice(open + 1, end)
  const properties = new Map<string, string>()
  for (const match of body.matchAll(/(--[\w-]+)\s*:\s*([^;]+);/g)) {
    properties.set(match[1]!, match[2]!.trim())
  }
  return properties
}

const all = flatten(json)
const light = all
  .filter(([path]) => !(path[0] === 'color' && path[1] === 'dark'))
  .map(([path, value]) => [path[0] === 'color' ? `--color-${path[2]}` : toProperty(path), value])
const dark = all
  .filter(([path]) => path[0] === 'color' && path[1] === 'dark')
  .map(([path, value]) => [`--color-${path[2]}`, value])

const media = css.slice(css.indexOf('@media (prefers-color-scheme: dark)'))
const blocks = {
  ':root': { expected: light, actual: block(':root {') },
  "[data-theme='dark']": { expected: dark, actual: block("[data-theme='dark'] {") },
  'prefers-color-scheme: dark': {
    expected: dark,
    actual: block(':root:not([data-theme]) {', media),
  },
}

describe('design tokens', () => {
  it('reads tokens from both colour themes and every other group', () => {
    expect(light.length).toBeGreaterThan(50)
    expect(dark.length).toBeGreaterThan(10)
  })

  describe.each(Object.entries(blocks))('%s in tokens.css', (_, { expected, actual }) => {
    it('declares every token from tokens.json with the same value', () => {
      const mismatches = expected
        .filter(([name, value]) => actual.get(name!) !== value)
        .map(([name, value]) => `${name}: json ${value}, css ${actual.get(name!) ?? 'missing'}`)

      expect(mismatches).toEqual([])
    })

    it('declares no token that tokens.json lacks', () => {
      const names = new Set(expected.map(([name]) => name))

      expect([...actual.keys()].filter((name) => !names.has(name))).toEqual([])
    })
  })
})
