import { readFileSync } from 'node:fs'
import { createRequire } from 'node:module'
import { dirname, join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { componentRoots, repoRoot, vueFiles } from './repo-paths'

// The self-hosted faces in fonts.css must carry the family names the --font-* tokens ask for,
// load from the bundled packages only, swap in without blocking text, and cover Georgian and
// the lari sign (Georgia is the first market, ADR 0021).

const stripComments = (css: string) => css.replace(/\/\*[\s\S]*?\*\//g, '')
const read = (path: string) => stripComments(readFileSync(join(repoRoot, path), 'utf8'))
const fonts = read('src/Frontend.Shared/src/styles/fonts.css')
const tokens = read('docs/design/tokens.css')
const require = createRequire(import.meta.url)

type Range = [number, number]

/** 'U+0000-00FF, U+0131' -> [[0x0, 0xff], [0x131, 0x131]]. */
function parseRanges(value: string): Range[] {
  return value.split(',').map((part) => {
    const [from, to = from] = part.trim().replace(/^U\+/i, '').split('-') as [string, string?]
    return [parseInt(from, 16), parseInt(to, 16)]
  })
}

const covers = (ranges: Range[], codePoint: number) =>
  ranges.some(([from, to]) => from <= codePoint && codePoint <= to)

function parseFaces(css: string) {
  return [...css.matchAll(/@font-face\s*\{([^}]*)\}/g)].map(([, body]) => {
    const get = (property: string) =>
      body!.match(new RegExp(String.raw`(?:^|;)\s*${property}\s*:\s*([^;]+);`))?.[1]?.trim()
    return {
      family: get('font-family')?.replace(/['"]/g, ''),
      display: get('font-display'),
      weight: get('font-weight'),
      urls: [...body!.matchAll(/url\(\s*['"]?([^'")]+)['"]?\s*\)/g)].map(([, url]) => url!),
      ranges: parseRanges(get('unicode-range') ?? ''),
    }
  })
}

const faces = parseFaces(fonts)
const file = (face: (typeof faces)[number]) => face.urls[0]!.split('/').at(-1)!

// Font families of each --font-* token on :root, quoted ones only (the system fallbacks are
// bare keywords), e.g. --font-body -> ['Inter', 'Noto Sans Georgian'].
const tokenFamilies = new Map(
  [...tokens.matchAll(/(--font-(?:display|body|mono))\s*:\s*([^;]+);/g)].map(([, name, value]) => [
    name!,
    [...value!.matchAll(/'([^']+)'/g)].map(([, family]) => family!),
  ]),
)

const georgianFamily = 'Noto Sans Georgian'

// Weights each family is used at. Mirrors the Typography table in docs/design/README.md,
// which points back here: change both together. Noto Sans Georgian stands in for all three
// families, so it covers every weight any of them uses.
const designWeights: Record<string, string> = {
  'Space Grotesk': '500 700',
  Inter: '400 700',
  'JetBrains Mono': '400 500',
  [georgianFamily]: '400 700',
}

// Files that hold a glyph for the lari sign, checked with fontTools (getBestCmap) when added.
// Space Grotesk's and JetBrains Mono's latin-ext files list U+20BE in their unicode-range but
// have no glyph for it, so a token reaches the lari sign only through one of these.
const filesWithLari = new Set([
  'inter-latin-ext-wght-normal.woff2',
  'noto-sans-georgian-latin-ext-wght-normal.woff2',
])

const lari = 0x20be
// Mkhedruli, the Georgian alphabet in everyday use (U+10D0-U+10FF).
const mkhedruli = Array.from({ length: 0x10ff - 0x10d0 + 1 }, (_, i) => 0x10d0 + i)

// Font CDNs, anywhere in a file, and CSS url()/@import of any absolute or protocol-relative URL.
const fontHost =
  /fonts\.googleapis\.com|fonts\.gstatic\.com|use\.typekit\.net|fonts\.bunny\.net|api\.fontshare\.com|fonts\.cdnfonts\.com/i
const remoteCssUrl = /url\(\s*['"]?(?:https?:)?\/\/|@import\s+(?:url\(\s*)?['"]?(?:https?:)?\/\//i

describe('self-hosted fonts', () => {
  it('has a face for every family of every --font-* token, and no other family', () => {
    expect([...tokenFamilies.keys()].sort()).toEqual([
      '--font-body',
      '--font-display',
      '--font-mono',
    ])
    const tokenFamilyNames = new Set([...tokenFamilies.values()].flat())
    expect(new Set(faces.map((face) => face.family))).toEqual(tokenFamilyNames)
  })

  it.each([...tokenFamilies])(
    '%s lists Noto Sans Georgian right after its Latin family',
    (_, families) => {
      expect(families).toHaveLength(2)
      expect(families[1]).toBe(georgianFamily)
    },
  )

  it.each(faces)('$family swaps in and covers only the weights the design uses', (face) => {
    expect(face.display).toBe('swap')
    expect(face.weight).toBe(designWeights[face.family!])
  })

  it.each(faces)('$family loads a bundled woff2 file, never a remote host', (face) => {
    expect(face.urls).toHaveLength(1)
    const [url] = face.urls
    expect(url).toMatch(
      /^@fontsource-variable\/[\w-]+\/files\/[\w-]+-(?:latin|latin-ext|georgian)-wght-normal\.woff2$/,
    )
    expect(() => require.resolve(url!)).not.toThrow()
  })

  it.each(faces)('$family limits each file to the range fontsource cut it for', (face) => {
    // The package's own wght.css lists the unicode-range each subset file was cut to.
    const url = face.urls[0]!
    const packageCss = stripComments(
      readFileSync(join(dirname(require.resolve(url)), '..', 'wght.css'), 'utf8'),
    )
    const packageFace = parseFaces(packageCss).find((candidate) =>
      candidate.urls.some((candidateUrl) => candidateUrl.endsWith(`/${file(face)}`)),
    )
    expect(packageFace, `${file(face)} in the package's wght.css`).toBeDefined()
    for (const [from, to] of face.ranges) {
      expect(covers(packageFace!.ranges, from) && covers(packageFace!.ranges, to)).toBe(true)
    }
  })

  it('a face covers the Georgian alphabet U+10D0-U+10FF', () => {
    const georgian = faces.filter((face) =>
      mkhedruli.every((codePoint) => covers(face.ranges, codePoint)),
    )
    expect(georgian.map((face) => face.family)).toEqual([georgianFamily])
    expect(file(georgian[0]!)).toMatch(/-georgian-wght-normal\.woff2$/)
  })

  it('a face with a lari glyph covers U+20BE', () => {
    const lariFaces = faces.filter(
      (face) => covers(face.ranges, lari) && filesWithLari.has(file(face)),
    )
    expect(lariFaces.map((face) => face.family).sort()).toEqual(['Inter', georgianFamily])
  })

  // A face that lists U+20BE without the glyph downloads its file for nothing before the
  // browser moves on (Space Grotesk's latin-ext range is narrowed for this reason).
  it('only faces whose file has a lari glyph list U+20BE', () => {
    const claimers = faces.filter((face) => covers(face.ranges, lari))
    expect(claimers.map(file).filter((name) => !filesWithLari.has(name))).toEqual([])
  })

  it("Noto Sans Georgian's lari face carries U+20BE and nothing else", () => {
    const lariOnly = faces.filter(
      (face) =>
        face.family === georgianFamily &&
        file(face) === 'noto-sans-georgian-latin-ext-wght-normal.woff2',
    )
    expect(lariOnly).toHaveLength(1)
    expect(lariOnly[0]!.ranges).toEqual([[lari, lari]])
  })

  // Per token, the browser takes each character from the first family whose faces cover it
  // (and, for the lari sign, whose file has the glyph), before any system font.
  it.each([...tokenFamilies])(
    '%s reaches Georgian and the lari sign in a design font',
    (_, families) => {
      const facesOf = (family: string) => faces.filter((face) => face.family === family)
      for (const codePoint of mkhedruli) {
        expect(
          families.some((family) => facesOf(family).some((face) => covers(face.ranges, codePoint))),
        ).toBe(true)
      }
      const lariFamily = families.find((family) =>
        facesOf(family).some((face) => covers(face.ranges, lari) && filesWithLari.has(file(face))),
      )
      expect(lariFamily).toBeDefined()
    },
  )

  it('fonts.css makes no request to another host', () => {
    expect(fonts).not.toMatch(/https?:|\/\//)
  })

  // Every other place a font could be loaded from: the kit's base styles, every component of
  // the kit and of PrintX.Web (templates and styles), and the Nuxt head config.
  const sources = [
    'src/Frontend.Shared/src/styles/index.css',
    'src/PrintX/PrintX.Web/nuxt.config.ts',
    ...componentRoots.flatMap(vueFiles),
  ]

  it.each(sources)('%s loads no font from a remote host', (file) => {
    const source = readFileSync(join(repoRoot, file), 'utf8')

    expect(source).not.toMatch(fontHost)
    expect(source).not.toMatch(remoteCssUrl)
  })

  it('recognises remote font sources', () => {
    for (const sample of [
      "@import url('https://fonts.googleapis.com/css2?family=Inter')",
      '<link rel="stylesheet" href="https://use.typekit.net/abc.css">',
      'src: url(//fonts.gstatic.com/s/inter/v1/a.woff2)',
      '@import "https://example.com/fonts.css";',
    ]) {
      expect(fontHost.test(sample) || remoteCssUrl.test(sample)).toBe(true)
    }
  })
})
