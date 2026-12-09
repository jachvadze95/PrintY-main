/**
 * Finds values in CSS that should come from the design tokens: colours (literal or named), font
 * family names and lengths. The only lengths allowed are the spec's 1px borders and 2px focus
 * outlines, on border/outline width properties only, and full-viewport sizes (100vh, 100dvw...).
 * A small scanner instead of a Stylelint dependency; Stylelint can replace it later.
 */

const colourLiteral = /#[0-9a-f]{3,8}\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color)\(/i

// The CSS named colours (CSS Color 4), without `transparent` and `currentcolor`, which are not
// design values.
const namedColours = new Set(
  `aliceblue antiquewhite aqua aquamarine azure beige bisque black blanchedalmond blue blueviolet
  brown burlywood cadetblue chartreuse chocolate coral cornflowerblue cornsilk crimson cyan
  darkblue darkcyan darkgoldenrod darkgray darkgreen darkgrey darkkhaki darkmagenta
  darkolivegreen darkorange darkorchid darkred darksalmon darkseagreen darkslateblue
  darkslategray darkslategrey darkturquoise darkviolet deeppink deepskyblue dimgray dimgrey
  dodgerblue firebrick floralwhite forestgreen fuchsia gainsboro ghostwhite gold goldenrod gray
  green greenyellow grey honeydew hotpink indianred indigo ivory khaki lavender lavenderblush
  lawngreen lemonchiffon lightblue lightcoral lightcyan lightgoldenrodyellow lightgray
  lightgreen lightgrey lightpink lightsalmon lightseagreen lightskyblue lightslategray
  lightslategrey lightsteelblue lightyellow lime limegreen linen magenta maroon
  mediumaquamarine mediumblue mediumorchid mediumpurple mediumseagreen mediumslateblue
  mediumspringgreen mediumturquoise mediumvioletred midnightblue mintcream mistyrose moccasin
  navajowhite navy oldlace olive olivedrab orange orangered orchid palegoldenrod palegreen
  paleturquoise palevioletred papayawhip peachpuff peru pink plum powderblue purple
  rebeccapurple red rosybrown royalblue saddlebrown salmon sandybrown seagreen seashell sienna
  silver skyblue slateblue slategray slategrey snow springgreen steelblue tan teal thistle
  tomato turquoise violet wheat white whitesmoke yellow yellowgreen`.split(/\s+/),
)

// Absolute, font-relative and viewport-relative lengths. `%`, `fr` and unitless numbers are
// layout ratios, not design values.
const length =
  /(?<![\w-])(-?\d*\.?\d+)(px|rem|em|ex|ch|cap|ic|lh|rlh|pt|pc|cm|mm|in|q|[sdl]?v(?:w|h|i|b|min|max)|cq(?:w|h|i|b|min|max))\b/gi

// Only the width of a border or an outline (and the outline offset) may be 1px or 2px.
// Not border-radius or border-spacing: those take --radius-* and --space-* tokens.
const borderWidth =
  /^(?:border(?:-(?:top|right|bottom|left|block|inline)(?:-(?:start|end))?)?(?:-width)?|outline(?:-width|-offset)?)$/

const fontToken = /^(?:var\(--font-[\w-]+\)|inherit|initial|unset|revert)$/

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

/**
 * Words in a value outside custom property names, quoted strings and `url(...)`. A `var()`
 * fallback stays in, so `var(--x, red)` still shows `red`.
 */
function words(value: string): string[] {
  const bare = value.replace(/var\(\s*--[\w-]+|url\([^)]*\)|'[^']*'|"[^"]*"/gi, ' ').toLowerCase()
  return bare.match(/[a-z][a-z-]*/g) ?? []
}

export function findViolations(css: string): StyleViolation[] {
  const violations: StyleViolation[] = []
  for (const declaration of declarations(css)) {
    const separator = declaration.indexOf(':')
    if (separator < 0) continue
    const property = declaration.slice(0, separator).trim().toLowerCase()
    const value = declaration.slice(separator + 1).trim()
    const flag = (reason: string) => violations.push({ declaration, reason })

    if (colourLiteral.test(value) || words(value).some((word) => namedColours.has(word))) {
      flag('colour literal; use var(--color-*)')
    }

    if ((property === 'font-family' || property === 'font') && !fontToken.test(value)) {
      flag('font family; use var(--font-*)')
    }

    for (const [, amount, unit] of value.matchAll(length)) {
      const lower = unit!.toLowerCase()
      const border = borderWidth.test(property) && lower === 'px' && ['1', '2'].includes(amount!)
      const fullViewport = /^[sdl]?v[wh]$/.test(lower) && amount === '100'
      if (!border && !fullViewport) {
        flag('length; use a --space-*, --radius-*, --size-* or --text-* token')
      }
    }
  }
  return violations
}
