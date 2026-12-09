import { describe, expect, it } from 'vitest'
import { declarations, findViolations, styleBlocks } from './style-guard'

const reasons = (css: string) => findViolations(css).map((violation) => violation.reason)

describe('style guard', () => {
  it('extracts every style block from a component', () => {
    const sfc = '<template><p /></template><style scoped>a{}</style>\n<style>b{}</style>'

    expect(styleBlocks(sfc)).toEqual(['a{}', 'b{}'])
  })

  it('reads declarations without selectors, at-rules or comments', () => {
    const css = `/* note: 3px */
      .a:hover { color: var(--color-text); gap: var(--space-2) }
      @media (min-width: 40rem) { .b { margin: 0 } }`

    expect(declarations(css)).toEqual([
      'color: var(--color-text)',
      'gap: var(--space-2)',
      'margin: 0',
    ])
  })

  it.each([
    ['color: #fff', 'colour'],
    ['background: #1D4ED8', 'colour'],
    ['color: rgb(0 0 0)', 'colour'],
    ['color: rgba(0, 0, 0, 0.5)', 'colour'],
    ['color: hsl(200 50% 50%)', 'colour'],
    ["font-family: 'Inter', sans-serif", 'font family'],
    ['font-family: system-ui', 'font family'],
    ['font: 700 1rem Inter', 'font family'],
    ['padding: 0.75rem 1.5rem', 'length'],
    ['gap: 16px', 'length'],
    ['left: -10000px', 'length'],
    ['border-width: 3px', 'length'],
    ['outline: 0.1rem solid var(--color-focus-ring)', 'length'],
    ['color: red', 'colour'],
    ['background-color: white', 'colour'],
    ['border: 1px solid black', 'colour'],
    ['box-shadow: 0 0 0 1px RebeccaPurple', 'colour'],
    ['margin: 1em', 'length'],
    ['font-size: 12pt', 'length'],
    ['width: 50vw', 'length'],
    ['min-height: 80dvh', 'length'],
    ['letter-spacing: 0.1ch', 'length'],
    ['border-radius: 2px', 'length'],
    ['border-spacing: 1px', 'length'],
    ['border-top-left-radius: 1px', 'length'],
    ['color: var(--color-text, red)', 'colour'],
    ['background: var(--color-bg-surface, var(--color-bg-raised, white))', 'colour'],
    ['color: var(--color-text, #000)', 'colour'],
    ['margin-left: -100vw', 'length'],
    ['top: -100dvh', 'length'],
    ['border-width: -1px', 'length'],
  ])('flags %s', (css, reason) => {
    expect(reasons(`.x { ${css}; }`).some((found) => found.startsWith(reason))).toBe(true)
  })

  it.each([
    'color: var(--color-primary)',
    'font-family: var(--font-display)',
    'font-family: inherit',
    'padding: var(--space-3) var(--space-6)',
    'border-bottom: 1px solid var(--color-border)',
    'outline: 2px solid var(--color-focus-ring)',
    'outline-offset: 2px',
    'border-inline-start-width: 2px',
    'border-top: 1px solid var(--color-border)',
    'background-color: transparent',
    'color: currentColor',
    'white-space: nowrap',
    'width: 100%',
    'min-height: 100dvh',
    'grid-template-columns: max-content 1fr',
    'color: var(--color-text-muted)',
    'color: var(--color-text, var(--color-text-muted))',
    'background: var(--color-red-ish, transparent)',
    'min-height: 100vh',
    'transition: color var(--motion-fast) var(--motion-easing)',
    'z-index: 10',
  ])('allows %s', (css) => {
    expect(reasons(`.x { ${css}; }`)).toEqual([])
  })
})
