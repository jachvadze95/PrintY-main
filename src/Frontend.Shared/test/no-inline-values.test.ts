import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { componentRoots, repoRoot, vueFiles } from './repo-paths'
import { findViolations, styleBlocks } from './style-guard'

// Components take colours, fonts and sizes from the design tokens only
// (docs/standards/frontend.md, docs/design/README.md).

const files = componentRoots.flatMap(vueFiles)
const sheets: [string, string][] = [
  ...files.flatMap((file) =>
    styleBlocks(readFileSync(join(repoRoot, file), 'utf8')).map((css): [string, string] => [
      file,
      css,
    ]),
  ),
  [
    'src/Frontend.Shared/src/styles/index.css',
    readFileSync(join(repoRoot, 'src/Frontend.Shared/src/styles/index.css'), 'utf8'),
  ],
]

describe('no inline design values', () => {
  it('finds the kit and PrintX.Web components', () => {
    expect(files).toContain('src/Frontend.Shared/src/ui/UiButton.vue')
    expect(files).toContain('src/PrintX/PrintX.Web/app/components/AppHeader.vue')
  })

  it.each(sheets)('%s uses tokens only', (_, css) => {
    expect(findViolations(css)).toEqual([])
  })
})
