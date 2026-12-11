---
name: frontend-ux
description: Use when writing or changing React SPA UI in src/Autonomics/ClientApp — components, dashboard layout, charts and data tables, Tailwind 4 styling and tokens, responsive behavior, Radix primitives, or TypeScript conventions. Mandatory before any ClientApp UI change. Adapted from LetUsCook's hard-won rules.
---

# Web Frontend UX & Conventions (React SPA)

Layout and styling rules for `src/Autonomics/ClientApp`. Follow them exactly — most fix a bug LetUsCook shipped once.
The SPA is English only, single-user, and data-dense: a dashboard of numbers, tables and charts.

**Before writing any color class: read `src/Autonomics/ClientApp/src/index.css`.** It is the canonical source of truth:
every token value and resolution chain lives there.

## 1. Token-first styling — ZERO raw hex, no exceptions
All colors in components reference semantic Tailwind utility classes that resolve through the token system in
`index.css`. No `#rrggbb`, no `rgb()`, no `oklch()` literals in markup, chart configs included.

The semantic vocabulary (grow it in `index.css`, never inline):

| Class | Role |
| :-- | :-- |
| `text-primary` / `text-secondary` / `text-muted` / `text-faint` | Text tiers, in order of prominence |
| `bg-background` / `bg-surface` / `bg-surface-muted` | Page, cards and panels, muted fills and hover |
| `border-hairline` / `border-hairline-strong` | Default dividers and card outlines, emphasis borders |
| `bg-brand` / `text-brand` / `border-brand` | CTAs, active state, focus rings |
| `text-good` / `bg-good-subtle`, `text-bad` / `bg-bad-subtle`, `text-caution` | Directional signals (Condition Green / Red, better / worse deltas, warnings) |
| `--chart-1` … `--chart-6` (via `var()` in chart props) | Categorical series colors |

Rules:
1. **Before writing any color class**, grep `index.css` to confirm the token exists and resolves to the role you
   expect, in both `:root` and `.dark`.
2. **New color need?** Add a token in `index.css` (`:root` + `.dark` + `@theme inline`), then reference it.
3. **Check for orphan hex** after every change: `grep -En '#[0-9a-fA-F]{3,6}' <changed-tsx-files>` must return empty.
   **`-E`, not `-P`** — macOS BSD grep rejects `-P` (exit 2), so a `-P` check reports clean on any file.

## 2. Structural symmetry — no dark:-only markup branches
Light and dark themes differ ONLY in token VALUES, never in structure. `dark:` may swap a value; it must never add,
remove or reposition an element (`dark:hidden`, `dark:flex` are banned). If dark needs a different layout, the token
system is wrong — fix the token.

## 3. Numbers, deltas and data tables
- **Numerals**: `tabular-nums` on every column of numbers and every stat; right-align numeric table columns.
- **Units** are part of the value's display (`61 ms`, `5:31/km`, `80.6 kg`), formatted by one shared formatter module
  (`src/format/`), never ad hoc `toFixed` in a component. Missing values render as `—` with a tooltip saying why, never
  `0`, `NaN` or an empty cell.
- **Direction is semantic, not numeric**: a lower resting heart rate is good, a lower HRV is bad. The metric's
  definition (from the API) says which way is better; the delta color comes from that (`text-good` / `text-bad`),
  never from the sign alone.
- Long tables: sticky header, zebra via `bg-surface-muted` on alternate rows only when the table has more than ~10
  rows, horizontal scroll inside the card (never page-level).

## 4. Charts
- One chart library: Recharts v3 (user, 2026-12-09), wrapped in `src/components/charts/` (M1.14) so pages never
  import `recharts` directly.
- Series colors from `--chart-*` tokens; axes, grid and labels from text/hairline tokens; both themes checked.
- Every chart has: a title, units on the axis, a tooltip with the exact value and date, an empty state, and an
  accessible summary (`aria-label` or a visually hidden table).
- Time axes use the user's local (Pacific) dates the API returns; never re-derive day boundaries in the browser.

## 5. Verification bar — must pass before claiming done
1. **Build green:** `make test-client` and `cd src/Autonomics/ClientApp && npm run build` (TypeScript + Vite, 0 errors).
2. **Format and lint clean:** `npm run prettify && npm run lint:fix` on changed files (`make check` verifies).
3. **Orphan hex:** `grep -En '#[0-9a-fA-F]{3,}' <changed-tsx>` → empty.
4. **Token resolution confirmed** in both `:root` and `.dark`.
5. **Backend unbroken:** `make build` + `make test` when DTOs or routes moved; the wire-contract tests pass.
6. **Visual baselines:** any SPA change runs `make visual` (needs Rancher Desktop; `docs/features/visual-testing.md`).
   An intended pixel change is taken with `make visual-accept` in its **own** commit
   `tests: accept visual baselines for <why>`, never mixed with code, and every PNG it adds, changes or deletes is
   listed with its reason under `## Visual baselines` in the task report. Never accept a diff you did not look at
   (`make visual-report`). `make check-task` runs `make visual` when the SPA changed, `make check-batch` always.
7. **Design judgment calls surfaced:** any ambiguous visible layout decision is raised as an explicit question before
   committing — never buried in a closing note.

## 6. Anti-patterns — rejected, by name

| Anti-pattern | Why rejected |
| :-- | :-- |
| `!important` to force a color | Fix the token in `index.css`; `!important` hides the root cause. |
| Global primitive remap as a band-aid | Remapping a shade globally to fix one component breaks every other use. |
| Trusting a screenshot without confirming the build | The dev server may serve a stale build. |
| Inventing colors from a mockup's hex | The mockup is not authoritative; use the token that matches the role. |
| `dark:` structural branches | Fix the token layer instead. |
| Raw primitive shades for text that has a tier | Use the four text tiers. |
| Emojis for functional buttons or status | They render inconsistently and cannot take tokens; use Lucide React icons. |
| Computing analytics in the browser | Rollups, baselines and verdicts come from the API (`Autonomics.Analytics`); the SPA displays. |

## 7. Non-negotiables
- **Icons**: Lucide React for every functional button, status indicator and action.
- **No `any`**: strict TypeScript; cast to defined interfaces or `Record<string, unknown>`.
- **No unused imports/vars**: `tsc` fails on them.
- **Wire types**: API response types come from the shared wire definitions locked by `wireContract.json`; never
  hand-write a second shape for the same payload.
- **Touch targets ≥ 44px** on mobile controls (`h-11 w-11`).
- **Base path**: every URL is built from `import.meta.env.BASE_URL` (`/autonomics/`); never hard-code `/api`.

## 8. Tailwind CSS 4 & forms
- No `@tailwindcss/forms` plugin: style inputs explicitly with tokens and `accent-[var(--brand)]` for native controls.
- Scrollbar hiding: `[scrollbar-width:none] [&::-webkit-scrollbar]:hidden`.

## 9. Layout
- **App shell**: top status bar (sync status, re-auth banner, FitIndex upload) above the page; the Readiness Throttle
  card is the first element of the dashboard.
- **Responsive grid**: cards in `grid gap-4 sm:grid-cols-2 xl:grid-cols-4` for stats; tables and charts span the row.
- **Viewport leakage**: a `whitespace-nowrap` row inside an `items-start` column forces page-level horizontal scroll;
  use `items-stretch lg:items-start` on the column and `w-full` on the child and its scroll track.
- **Radix** dropdowns and popovers: anchor right with `absolute right-0 origin-top-right mt-2` and `z-50`.

## 10. Component testability — Presentational / Behavioral split
Every reusable component must render from **frozen props alone** — no hover, no clicks, no portals, no store — so it
can be tested and screenshotted.

**Decision rule:** does it touch the viewport edges (`fixed inset-0`), a portal, a store or context mutation, the
keyboard/`window`, or a non-deterministic value (`Date.now()`, `crypto.randomUUID()`)?
- **Yes → Behavioral.** Extract the markup into a sibling **Presentational** component; the Behavioral shell wires
  data and lifecycle and keeps the public export name. Covered by Vitest behavior tests.
- **No → Presentational.** Props in, deterministic markup out. Every hover/open/expanded state is a **prop**
  (`open`, `reveal`), never a gesture. Gets a Vitest render test.

Split names: `…Overlay` (shell) + `…Panel` (content); `Xxx` (container reading data) + `XxxView` (props only). Never
force a hover state in a test with a CSS arbitrary-variant hack; add a prop instead.
