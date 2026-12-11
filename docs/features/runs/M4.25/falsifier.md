# M4.25 — falsifier

## Round 1 — 5f3fff64 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I ran 16 mutations of my own in `worktrees/falsify-M4.25` and ran `vitest src/runs` after each one.
I expected every behaviour the brief asks for to turn red. 10 of them went red: `isJudged` ignoring the group basis
(2 failed), the More-deltas `<details open>` (2), the strip in reverse order (1), the info `<details open>` (2), the
basis panel moved outside its `<details>` (2), `block: "nearest"` (1), every cell emphasised (1), `isJudgedColumn`
ignoring the basis (3), the Date `th` not sticky (1) and delta tone forced muted (3). 6 layout-only mutations stayed
green: removing `scroll-mt-28`, `strong` on the rest deltas, removing the edge fade, panel not `absolute`, pill `h-9`
and no `overflow-x-auto`. vitest cannot see these; they are left to `make visual` and the phone check (Not reviewed).
`make visual` in the lane after the accept: exit 0, 68 passed, 16 skipped.

### Findings
none blocking.

### Done-when
- (1) Strip — met: `nav` "Workout types" comes after the sr-only h1 and the count line. Pills are in API order (the
  reverse mutation goes red), with `plural` runs, a `bg-current` dot inside the verdict tone, the sr-only verdict,
  `overflow-x-auto`, a hidden scrollbar, `useEdgeFade`, `h-11 sm:h-9`, `scrollIntoView({ block: "start" })`, id
  `runs-<type>`, `scroll-mt-28` and no history change. `verdicts.ts` holds the one copy, and the old copies are gone
  from `RunGroupView.tsx`.
- (2) Verdict header — met: the badge keeps its classes and icon, then the summary or `noSummary`. The window text is
  unchanged, the judging deltas are inline in `font-semibold`, and the summary reads `More deltas (8)` / `(7)` (both
  tested). Every delta keeps `role="group"`, `aria-label`, `formatSigned`, `Value` and `deltaTone`. `deltas === null`
  shows no window, no deltas and no disclosure (tested). The `judged` flag is on `deltaMetrics`.
- (3) Info popover — met: a `<details>` with a Lucide `Info` icon, aria-label "How this type is judged" and
  `h-11 w-11 sm:h-8 sm:w-8`. It has a focus-visible ring and a panel with `absolute z-50 mt-2`, tokens and
  `w-full max-w-sm`. It is closed by default (tested, open after a click) and adds no npm dependency.
- (4) Table — met: the sublabel is gone (fixture sets `workoutRule`), and the HR marker stays. Judged headers and
  cells carry their classes. Peak context columns stay muted and keep their title. Date `th`/`td` are `sticky left-0`,
  with `tr bg-surface` and `td bg-inherit`.
- Vitest — met: `vitest run src/runs` 48 passed in my worktree at HEAD. The new tests target new DOM and cannot pass
  at Base.
- Visual — met: only the four `runs-{mobile,desktop}-{light,dark}.png` changed, in their own commit 5f3fff6.
  `api-error-runs-*` is untouched. I opened the new `runs-mobile-light.png` (strip with edge fade, compact headers,
  no sideways scroll) and `runs-desktop-dark.png`. Both match the brief. The report's `## Visual baselines` section is
  not written yet: check it at `make end-task`.
- Phone check at 375 px on a local deploy — pending (implementer, in progress). This round does not cover it.
- `make check-task` — pending (comes after this round by design).

### Observations
- The judged set is written twice: `judged` on `deltaMetrics` and `judged` on `columns`. Tests pin both, but nothing
  makes them agree. Mapping each column to its `DeltaKey` would give one source.
- `useEdgeFade(row, "[data-none]", "")` passes a selector that matches nothing to skip the keep-active-in-view effect.
  This is harmless, but the hook's contract does not cover it.
- Header clearance: on a phone the sticky header is about 89 px (top row plus `h-11` nav) and `scroll-mt-28` is
  112 px. I estimated this from the classes. The phone check should confirm that a pill lands its h2 below the header.

### Not reviewed
- The phone check (strip scroll, the pill landing below the header, the open popover staying on screen at 375 px).
  `expectNoSidewaysScroll` checks only the closed popover, and the `absolute`/`max-w-sm` mutation survived vitest.
