import { readFileSync } from 'node:fs'
import { createRequire } from 'node:module'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { repoRoot } from './repo-paths'

// The self-hosted faces in fonts.css must carry the family names the --font-* tokens ask for,
// load from the bundled packages only, and swap in without blocking text.

const read = (path: string) =>
  readFileSync(join(repoRoot, path), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '')
const fonts = read('src/Frontend.Shared/src/styles/fonts.css')
const tokens = read('docs/design/tokens.css')
const require = createRequire(import.meta.url)

const faces = [...fonts.matchAll(/@font-face\s*\{([^}]*)\}/g)].map(([, body]) => {
  const get = (property: string) =>
    body!.match(new RegExp(String.raw`(?:^|;)\s*${property}\s*:\s*([^;]+);`))?.[1]?.trim()
  return {
    family: get('font-family')?.replace(/['"]/g, ''),
    display: get('font-display'),
    weight: get('font-weight'),
    urls: [...body!.matchAll(/url\(\s*['"]?([^'")]+)['"]?\s*\)/g)].map(([, url]) => url!),
  }
})

// First family of each --font-* token on :root, e.g. --font-body -> Inter.
const tokenFamilies = new Map(
  [...tokens.matchAll(/(--font-(?:display|body|mono))\s*:\s*'([^']+)'/g)].map(
    ([, name, family]) => [name!, family!],
  ),
)

// Weights each family is used at (docs/design/README.md, Typography).
const designWeights: Record<string, string> = {
  'Space Grotesk': '500 700',
  Inter: '400 700',
  'JetBrains Mono': '400 500',
}

describe('self-hosted fonts', () => {
  it('has one face for the first family of every --font-* token', () => {
    expect([...tokenFamilies.keys()].sort()).toEqual([
      '--font-body',
      '--font-display',
      '--font-mono',
    ])
    expect(faces.map((face) => face.family).sort()).toEqual([...tokenFamilies.values()].sort())
  })

  it.each(faces)('$family swaps in and covers only the weights the design uses', (face) => {
    expect(face.display).toBe('swap')
    expect(face.weight).toBe(designWeights[face.family!])
  })

  it.each(faces)('$family loads a bundled latin woff2 file, never a remote host', (face) => {
    expect(face.urls).toHaveLength(1)
    const [url] = face.urls
    expect(url).toMatch(/^@fontsource-variable\/[\w-]+\/files\/[\w-]+-latin-wght-normal\.woff2$/)
    expect(() => require.resolve(url!)).not.toThrow()
  })

  it('makes no request to a third-party font host', () => {
    expect(fonts).not.toMatch(/https?:|\/\/|fonts\.googleapis|fonts\.gstatic/)
  })
})
