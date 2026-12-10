# Design spec: PrintX and PrintY

The visual direction for both products, chosen by the product owner on 2026-12-09 in the [design canvas](https://claude.ai/artifact/THwge9kkSxMwiJXcE3zSiT). The canvas holds every option that was shown; this file records what was picked and the rules that follow from it.

- Tokens: [tokens.json](tokens.json) is the source of truth; [tokens.css](tokens.css) mirrors it as CSS custom properties.
- The UI kit in `src/Frontend.Shared` (#92) imports the tokens. Components use tokens only: no hex values, font names or pixel spacing written into components (see [frontend standards](../standards/frontend.md)).

## Principles

1. **The models are the colour.** Neutral grounds and one brand blue, so users' 3D models and thumbnails stand out.
2. **One system, two themes.** Light ("Studio") and dark ("Midnight") share fonts, spacing, radius and layout. Only colour tokens change.
3. **AI creation is the headline.** PrintX leads with "describe it and we make it printable"; the shop sits right under it.
4. **Ops screens are dense and calm.** PrintY favours tables, status dots and mono numbers over decoration.
5. **Accessible as drawn.** Every text colour passes WCAG AA on every background in both themes.

## Themes

| | PrintX (customer site) | PrintY (ops app) |
| --- | --- | --- |
| Default | System preference, light when unknown | Dark |
| Switch | Theme button in the header, stored per user | Same |

Mechanism: light tokens on `:root`; dark tokens under `[data-theme='dark']`. With no `data-theme` set, `prefers-color-scheme: dark` applies the dark tokens. The app sets `data-theme` on `<html>` when the user picks a theme.

## Colour

| Token (`--color-*`) | Light | Dark | Use |
| --- | --- | --- | --- |
| `bg-ground` | `#F8FAFC` | `#0B0F14` | Page background |
| `bg-surface` | `#FFFFFF` | `#151B24` | Cards, panels, header, inputs |
| `bg-raised` | `#F1F5F9` | `#1C2430` | Thumbnails, progress tracks, queue items |
| `bg-tint` | `#EFF4FF` | `#14243A` | Hero bands, selected option, active nav, 3D viewport |
| `border` | `#E2E8F0` | `#2A3444` | All 1px borders and dividers |
| `text` | `#0F172A` | `#E6EDF3` | Body and headings |
| `text-muted` | `#475569` | `#9AA8BA` | Secondary text, labels, meta |
| `primary` | `#2563EB` | `#60A5FA` | Brand, primary buttons, links, progress, selection |
| `primary-hover` | `#1D4ED8` | `#93C5FD` | Hover on primary |
| `on-primary` | `#FFFFFF` | `#0B0F14` | Text on primary |
| `accent` | `#F97316` | `#38BDF8` | Badges only (e.g. "Printable", "AI generated"); never for text on ground |
| `on-accent` | `#0F172A` | `#0B0F14` | Text on accent |
| `success` / `warning` / `danger` | `#15803D` / `#B45309` / `#B91C1C` | `#4ADE80` / `#FBBF24` / `#F87171` | Status dots, alerts, validation |
| `idle` | `#475569` | `#9AA8BA` | Idle or offline status |
| `focus-ring` | `#2563EB` | `#60A5FA` | 2px focus outline, 2px offset |

Contrast (checked): `text` 13:1 or more, `text-muted` 6.5:1 or more, `primary` 4.7:1 or more on every background token in both themes; `on-primary` on `primary` 5.2:1 (light) and 7.6:1 (dark). Status never relies on colour alone: always a dot plus a word ("Printing", "Error").

## Typography

| Role | Font | Weights |
| --- | --- | --- |
| Display (headings, logo, KPIs) | Space Grotesk | 500, 600, 700 |
| Body (UI, text) | Inter | 400, 500, 600, 700 |
| Mono (sizes, times, temps, file names, prices) | JetBrains Mono | 400, 500 |

| Georgian script, in all three roles | Noto Sans Georgian | 400, 500, 600, 700 |

All four are SIL Open Font License. Self-host them (no runtime Google Fonts call); the UI kit picks the loading method.

Georgia is the first market (ADR 0021). Every `--font-*` token lists Noto Sans Georgian right after its Latin family, so Georgian text renders in the design fonts, not the system font. The lari sign (₾, U+20BE) comes from Inter in body text; Space Grotesk and JetBrains Mono have no glyph for it, so in headings and mono it comes from Noto Sans Georgian.

The UI kit loads these weights in `src/Frontend.Shared/src/styles/fonts.css`, and `src/Frontend.Shared/test/fonts.test.ts` repeats the weights table above to check it. Change the table, `fonts.css` and the test together.

Scale (`--text-*`): xs 12, sm 14, md 16, lg 18, xl 22, 2xl 28, 3xl 36, 4xl 44, 5xl 60 px. Headings use `--leading-tight` and `--tracking-display`; body uses `--leading-normal`, long text `--leading-relaxed`. Eyebrow labels: mono, xs, uppercase, `--tracking-label`, muted.

| Use | Size | Font |
| --- | --- | --- |
| Hero heading | 5xl (3xl on phones) | Display 700 |
| Page title | 3xl (PrintY: 2xl) | Display 600 to 700 |
| Section title | 2xl | Display 600 |
| Card title | md | Body 600 |
| Body | md; PrintY tables sm | Body 400 |

## Spacing, radius, sizes

- Spacing on a 4px grid: `--space-1` (4) to `--space-18` (72). Cards pad 16 to 24, sections gap 24 to 56.
- Radius: `sm` 8 (inputs, small buttons, PrintY controls), `md` 10 (buttons), `lg` 14 (cards), `xl` 20 (hero panels), `pill` (chips, badges, progress).
- Controls: 44px minimum height (touch target); 40px compact in PrintY toolbars; 52px for the main call to action in a panel.
- Content max width 1280px with 40px side padding (16px on phones). PrintY sidebar 240px.
- Elevation: borders, not shadows. A shadow is allowed only on overlays (menus, dialogs).

## Components (UI kit starting set)

- **Button**: primary (filled `primary`), secondary (surface + border), ghost (text only). Radius `md`. Icon-only buttons are square, with `aria-label`.
- **Input, select, textarea**: surface background, 1px border, radius `sm`, visible label above.
- **Option card** (radio as card): border, selected state = 2px `primary` border + `bg-tint`. Used for buy options, pay-with, delivery.
- **Card**: surface, border, radius `lg`; model cards have a `bg-raised` thumbnail and a title + mono price row.
- **Badge**: pill, `accent` with `on-accent`, xs bold.
- **Status**: 8px dot in a status colour + the status word.
- **Progress bar**: 6 to 8px pill, `bg-raised` track; fill `primary` (PrintX) or the status colour (PrintY).
- **3D viewport**: `bg-tint` stage, radius `xl`, toolbar (rotate, zoom, build plate) top right, mono dimensions and estimates bottom left.
- Icons: 2px stroke line icons at 18 to 20px (one set, chosen in the UI kit).

## Key screens (chosen layouts)

The canvas artboard for each is named in parentheses. Build them responsive: they stack to one column on phones.

1. **PrintX home: "Create first"** (canvas Home A). Header (logo, Shop, Create with AI, Upload, My models, cart, Sign in). Tinted hero: eyebrow, big heading, one line of copy, a prompt bar (text input + reference image button + Generate), example prompt chips, and a line showing the payment source ("Platform credits · Use my own API key"). Below: "Trending in the shop" grid of model cards.
2. **AI generation: "Studio split"** (canvas Generate A). Left panel: prompt, optional reference image, style (segmented), pay with (platform credits or own provider key, as option cards), Generate button showing the cost. Right: large 3D viewport, then 4 candidates, then actions (Save to my models, Order a print, Refine). Past generations live under My models.
3. **Model page: viewer + buy box** (canvas Model A). Breadcrumb. Left: viewport and view thumbnails. Right: buy box with title, maker, option cards (download personal, download commercial, order a print), material and size selects, colour swatches, ship estimate, Add to cart. Below: tabs (Description, Print settings, Files, Reviews) and a mono spec line.
4. **Checkout: one page** (canvas Checkout A). Numbered sections (Contact, Shipping address, Payment) on the left, then the Pay button; order summary on the right with items, subtotal, shipping, total and the print lead time.
5. **PrintY ops home: "Table + queue"** (canvas PrintY B). Sidebar (Dashboard, Printers, Jobs and queue, Schedule, Materials, Slicing, Reports). Top bar with search and New job. KPI tiles (printing, queued, needs attention, utilisation). Printer table (printer, status, job, progress with time left, material, temps) with the job queue on the right. The card grid and the timeline from the other options are candidates for a view toggle and the Schedule page.

## Accessibility

- Text contrast AA in both themes (table above); recheck any new token.
- Keyboard: every control reachable, visible `focus-ring`; real `<button>`, `<a>`, `<input>` with labels.
- Status uses dot + word; charts and progress also show the number.
- Respect `prefers-reduced-motion`: no motion beyond `--motion-normal` fades, and the 3D viewer does not auto-rotate.

## Changing the design

Token or layout changes go through an issue and PR that update `tokens.json`, `tokens.css` and this file together. A change to the brand colour, fonts or theme model is the product owner's decision.
