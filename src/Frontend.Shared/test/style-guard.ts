/**
 * Finds values in CSS that should come from the design tokens: colours, font family names and
 * px/rem lengths. The only lengths allowed are the spec's 1px borders and 2px focus outlines.
 * A small scanner instead of a Stylelint dependency; Stylelint can replace it later.
 */

const colour = /#[0-9a-f]{3,8}\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color)\(/i
const length = /(?<![\w-])-?(\d*\.?\d+)(px|rem)\b/gi
const tokenOrKeyword = /^(?:var\(--font-[\w-]+\)|inherit|initial|unset|revert)$/

export interface StyleViolation {
  declaration: string
  reason: string
}

/** The contents of every `<style>` block in a single-file component. */
export function styleBlocks(sfc: string): string[] {
  return [...sfc.matchAll(/<style\b[^>]*>([\s\S]*?)<\/style>/g)].map((match) => match[1]!)
}

/** Declarations (`property: value`) in a stylesheet, without selectors, at-rule preludes or comments. */
export function declarations(css: string): string[] {
  const result: string[] = []
  for (const match of css.replace(/\/\*[\s\S]*?\*\//g, '').matchAll(/([^{};]*)([{};]|$)/g)) {
    const text = match[1]!.trim()
    if (text && match[2] !== '{' && !text.startsWith('@')) result.push(text)
    if (match[0] === '') break
  }
  return result
}

export function findViolations(css: string): StyleViolation[] {
  const violations: StyleViolation[] = []
  for (const declaration of declarations(css)) {
    const separator = declaration.indexOf(':')
    if (separator < 0) continue
    const property = declaration.slice(0, separator).trim().toLowerCase()
    const value = declaration.slice(separator + 1).trim()
    const flag = (reason: string) => violations.push({ declaration, reason })

    if (colour.test(value)) flag('colour literal; use var(--color-*)')

    if ((property === 'font-family' || property === 'font') && !tokenOrKeyword.test(value)) {
      flag('font family; use var(--font-*)')
    }

    const isBorder = property.startsWith('border') || property.startsWith('outline')
    for (const [, amount, unit] of value.matchAll(length)) {
      const allowed = isBorder && unit!.toLowerCase() === 'px' && ['1', '2'].includes(amount!)
      if (!allowed) flag('length; use a --space-*, --radius-*, --size-* or --text-* token')
    }
  }
  return violations
}
