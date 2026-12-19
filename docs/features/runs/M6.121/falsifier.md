# M6.121 — falsifier

## Round 1 — 437a00d5 (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I moved `<OptimalRangeLegend />` inside the 3-column grid div in `LoadFocusBars.tsx` (`E4`); I
expected `LoadFocusBars.test.tsx` to catch it, but all 7 tests stayed green because `compareDocumentPosition`
with `DOCUMENT_POSITION_FOLLOWING` is truthy for a descendant (`DOCUMENT_POSITION_FOLLOWING | CONTAINED_BY`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Removed `family.id === "load"` caption suppression in `WellnessView.tsx:298` and rendered `caption` unconditionally alongside `<LoadFocusBars />`; ran `WellnessView.test.tsx -t "load focus"` | fix: WellnessView.tsx:298 | caught: 2 failed (`renders the load focus card...` and `shows no load focus card or caption...` saw `<p>Load focus, Wed, Nov 11: Anaerobic shortage</p>`) |
| E2 | Removed the non-load `caption` fallback branch in `WellnessView.tsx:304` (rendered only `{family.id === "load" && <LoadFocusBars days={data.days} />}`); ran all 49 tests in `WellnessView.test.tsx` | fix: WellnessView.tsx:304 | equivalent: all 49 passed; only `load` defines `caption` in `wellnessFamilies.ts:188` and `WellnessBody` is unexported, so the non-load branch is unreachable today |
| E3 | Changed `lg:grid-cols-3` to `lg:grid-cols-2` in `LoadFocusBars.tsx:81`; ran `LoadFocusBars.test.tsx` | Done-when 1 | caught: 1 failed (`Expected the element to have class: grid gap-4 lg:grid-cols-3`, received `grid gap-4 lg:grid-cols-2`) |
| E4 | Moved `<OptimalRangeLegend />` inside `<div className="grid gap-4 lg:grid-cols-3">` in `LoadFocusBars.tsx:86`; ran `LoadFocusBars.test.tsx` | Done-when 1 | escaped: all 7 passed because `compareDocumentPosition & DOCUMENT_POSITION_FOLLOWING` matches descendants inside the grid |
| E5 | Inverted `rows.length === candidates.length` to `!==` in `LoadFocusBars.tsx:31`; ran `LoadFocusBars.test.tsx` | fix: LoadFocusBars.tsx:31 | caught: 7 failed (component returned `null` for full days) |
| E6 | Inspected `latest === null \|\| latest.loadBalanceFeedback === null` in `LoadFocusBars.tsx:25` and `rowsOf` empty-state tests in `LoadFocusBars.test.tsx:50-61` | fix: LoadFocusBars.tsx:25 | equivalent: `latest.loadBalanceFeedback === null` is unreachable TS narrowing after `.filter((day) => day.loadBalanceFeedback !== null)`; `latest === null` path is exercised by `emptyDay("2026-11-10")` at line 59 |
| E7 | Ran `npx vitest run src/wellness/LoadFocusBars.test.tsx src/wellness/WellnessView.test.tsx` in lane | Done-when 3 | caught: baseline green (`Test Files 2 passed (2)`, `Tests 56 passed (56)`) |
| E8 | Checked `git show --stat 85f856a` and `437a00d` plus `grep` for orphan hex colors in changed `.tsx` files | Done-when 4 | caught: code and baseline commits are cleanly separated, scope matches brief, `NO ORPHAN HEX` |
| E9 | Ran `git grep -n "max-w-sm\|LoadFocusBars\|loadFocusCaption" src/Autonomics/ClientApp/src/` to check other paths into the narrow-bars / floating-caption defect | bug class: src/Autonomics/ClientApp/src/ | caught: no other caller of `LoadFocusBars`, no remaining `max-w-sm` in `wellness/` (only popover in `RunGroupView.tsx:299` and modal in `GarminLoginOverlay.tsx:120`), and `TrainingSnapshotView.tsx` only imports `LoadFocusRow`/`OptimalRangeLegend` |
### Findings
1. `LoadFocusBars.test.tsx:103` does not verify that `OptimalRangeLegend` is rendered outside (under) the 3-column
   grid: moving `<OptimalRangeLegend />` inside `<div className="grid gap-4 lg:grid-cols-3">` keeps all 7 tests
   green because `compareDocumentPosition(legend) & Node.DOCUMENT_POSITION_FOLLOWING` is truthy for a descendant.
   — `npx vitest run src/wellness/LoadFocusBars.test.tsx` in scratch worktree with legend inside grid — smallest fix:
   add `expect(grid).not.toContainElement(legend);` next to line 103 in `LoadFocusBars.test.tsx`.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/wellness-load-desktop-light.png | Full-width Load focus card aligned with the chart cards below: `Load focus` left, `Wed, Nov 18` right, semibold `Balanced` line, 3-column bar grid (`Anaerobic` 25, `High aerobic` 111, `Low aerobic` 162) with `gap-4` separation, `Optimal range` legend below the grid, no duplicate floating caption, zero PII (opened top crop too) | right: matches TimeSeriesChart frame/header, TrainingSnapshotView feedback line, and 3-column desktop spec |
| pages.spec.ts/wellness-load-mobile-light.png | Full-width Load focus card at 375 px: `Load focus` left, `Wed, Nov 18` right, semibold `Balanced` line, three stacked bars with right-aligned tabular values (`25`, `111`, `162`) in one column, `Optimal range` legend underneath, no duplicate floating caption, zero PII (opened top crop too) | right: matches mobile chart card framing and stacked layout; clipped top tabs match BASE |
### Outside the change
none
### Done-when
- `LoadFocusBars` renders a full-width card with header, semibold feedback, 3-column grid from `lg`,
  `OptimalRangeLegend` under the grid, and returns `null` when `rowsOf(days)` is `null` — met: production JSX
  verified in `LoadFocusBars.tsx:73-87` and both updated baselines; header/feedback classes match
  `TimeSeriesChart.tsx:313-320` and `TrainingSnapshotView.tsx:229`
- `WellnessView.tsx` renders `<LoadFocusBars days={data.days} />` directly for `family.id === "load"` without the
  floating `caption` row; Dashboard card unchanged — met: `git diff --stat` confirms `TrainingSnapshotView.tsx`,
  `snapshot.ts`, and `wellnessFamilies.ts` untouched; `E1` caught restoring the duplicate caption
- Vitest tests lock the card structure (title, day, feedback, three rows in `grid gap-4 lg:grid-cols-3`, no
  `sm:max-w-sm`, legend under grid, no floating duplicate caption) — NOT met: `E4` escaped
  `LoadFocusBars.test.tsx:103` when `<OptimalRangeLegend />` was moved inside the grid div
- Visual baselines updated via `make visual-accept`, opened and verified visually, and listed under
  `## Visual baselines` in the report — met: both PNGs opened beside BASE
  (`git show 9892f772b35afab1b3d1e09eeaae66642776f8ef:...`) and top crops inspected; report listing pending after GO
- `make check`, targeted vitest tests, falsifier `TASK: GO` stamped, `make check-task` green, and
  `make end-task ID=M6.121` — pending: falsifier GO, stamp, `check-task`, and `end-task`
### Observations
- `LoadFocusBars.test.tsx:75` does not explicitly assert `w-full` on `<section>`, though `<section>` is a block
  element inside the page layout.
- The `wellness-load-mobile-light.png` top nav (`ard` / `Wellness`) and family pills (`HRV and`) clip horizontally
  identically to BASE; pre-existing and untouched by M6.121.
### Not reviewed
none

## Round 2 — 0bf2d353 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-applied `E4` (moved `<OptimalRangeLegend />` inside the 3-column grid div in `LoadFocusBars.tsx`)
at `0bf2d353`; I expected `LoadFocusBars.test.tsx:103` to fail, and it failed with
`expect(element).not.toContainElement(element)`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E4 | Re-applied Round 1 `E4`: moved `<OptimalRangeLegend />` inside `<div className="grid gap-4 lg:grid-cols-3">` in `LoadFocusBars.tsx:86`; ran `LoadFocusBars.test.tsx` at `0bf2d353` | Done-when 1 | caught: 1 failed at `LoadFocusBars.test.tsx:103` (`expect(grid).not.toContainElement(legend)`) |
| E10 | Moved `<OptimalRangeLegend />` above `<div className="grid gap-4 lg:grid-cols-3">` in `LoadFocusBars.tsx:81`; ran `LoadFocusBars.test.tsx` at `0bf2d353` | Done-when 1 | caught: 1 failed at `LoadFocusBars.test.tsx:104` (`DOCUMENT_POSITION_FOLLOWING` returned `0`) |
| E11 | Ran clean `npx vitest run src/wellness/LoadFocusBars.test.tsx` in lane at `0bf2d353` | Done-when 3 | caught: baseline green (`Test Files 1 passed (1)`, `Tests 7 passed (7)`) |
| E12 | Checked `git diff 437a00d5..0bf2d353` to verify only `LoadFocusBars.test.tsx:103` changed (production code and baselines unchanged) | bug class: src/Autonomics/ClientApp/src/ | caught: single-line test fix only; Round 1 `E1`, `E2`, `E3`, `E5`, `E6`, `E9` remain valid at `0bf2d353` |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/wellness-load-desktop-light.png | Unchanged since Round 1 (`git diff 437a00d5..0bf2d353` touches only `LoadFocusBars.test.tsx`); opened in Round 1 beside BASE: full-width Load focus card, header, `Balanced`, 3-column bar grid, `Optimal range` legend below grid, no duplicate caption, zero PII | right: matches TimeSeriesChart frame/header, TrainingSnapshotView feedback line, and 3-column desktop spec |
| pages.spec.ts/wellness-load-mobile-light.png | Unchanged since Round 1 (`git diff 437a00d5..0bf2d353` touches only `LoadFocusBars.test.tsx`); opened in Round 1 beside BASE: full-width card at 375 px, stacked bars, aligned tabular values, `Optimal range` legend underneath, no duplicate caption, zero PII | right: matches mobile chart card framing and stacked layout; clipped top tabs match BASE |
### Outside the change
none
### Done-when
- `LoadFocusBars` renders a full-width card with header, semibold feedback, 3-column grid from `lg`,
  `OptimalRangeLegend` under the grid, and returns `null` when `rowsOf(days)` is `null` — met: production JSX
  verified in `LoadFocusBars.tsx:73-87` and both updated baselines; header/feedback classes match
  `TimeSeriesChart.tsx:313-320` and `TrainingSnapshotView.tsx:229`
- `WellnessView.tsx` renders `<LoadFocusBars days={data.days} />` directly for `family.id === "load"` without the
  floating `caption` row; Dashboard card unchanged — met: `git diff --stat` confirms `TrainingSnapshotView.tsx`,
  `snapshot.ts`, and `wellnessFamilies.ts` untouched; Round 1 `E1` caught restoring the duplicate caption
- Vitest tests lock the card structure (title, day, feedback, three rows in `grid gap-4 lg:grid-cols-3`, no
  `sm:max-w-sm`, legend under grid, no floating duplicate caption) — met: `E4` now caught at
  `LoadFocusBars.test.tsx:103` and `E10` caught at `LoadFocusBars.test.tsx:104`; `E11` green (7/7)
- Visual baselines updated via `make visual-accept`, opened and verified visually, and listed under
  `## Visual baselines` in the report — met: both PNGs opened in Round 1 beside BASE
  (`git show 9892f772b35afab1b3d1e09eeaae66642776f8ef:...`) and unchanged in `0bf2d353`; report listing pending
- `make check`, targeted vitest tests, falsifier `TASK: GO` stamped, `make check-task` green, and
  `make end-task ID=M6.121` — pending: stamp, `check-task`, and `end-task`
### Observations
- Round 1 observations still apply (no `w-full` test assertion; pre-existing clipped top tabs on mobile shot).
### Not reviewed
none

## Round 3 — 0bf2d353 (re-check of round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I changed the `if (focus === null)` return branch at `LoadFocusBars.tsx:67` to render
`<section aria-label="Load focus" />` instead of `null`; I expected `LoadFocusBars.test.tsx` to catch the non-empty
DOM, and 1 test failed (`expect(element).toBeEmptyDOMElement()` at `LoadFocusBars.test.tsx:56`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E13 | Changed `if (focus === null)` in `LoadFocusBars.tsx:67` to return `<section aria-label="Load focus" />` instead of `null`; ran `LoadFocusBars.test.tsx` at `0bf2d353` | fix: LoadFocusBars.tsx:67 | caught: 1 failed (`reads the latest day that has a load focus and draws nothing without a value`, line 56) |
| E14 | Listed all added branch lines in `git diff -U0 9892f772b35afab1b3d1e09eeaae66642776f8ef` across both changed `.tsx` files | bug class: src/Autonomics/ClientApp/src/wellness/ | caught: all 5 code branch lines covered (`LoadFocusBars.tsx:25` E6, `:31` E5, `:67` E13; `WellnessView.tsx:298` E1, `:304` E2) |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/wellness-load-desktop-light.png | Unchanged since Round 1 (`0bf2d353` touches only `LoadFocusBars.test.tsx`); opened in Round 1 beside BASE: full-width Load focus card, header, `Balanced`, 3-column bar grid, `Optimal range` legend below grid, no duplicate caption, zero PII | right: matches TimeSeriesChart frame/header, TrainingSnapshotView feedback line, and 3-column desktop spec |
| pages.spec.ts/wellness-load-mobile-light.png | Unchanged since Round 1 (`0bf2d353` touches only `LoadFocusBars.test.tsx`); opened in Round 1 beside BASE: full-width card at 375 px, stacked bars, aligned tabular values, `Optimal range` legend underneath, no duplicate caption, zero PII | right: matches mobile chart card framing and stacked layout; clipped top tabs match BASE |
### Outside the change
none
### Done-when
- `LoadFocusBars` renders a full-width card with header, semibold feedback, 3-column grid from `lg`,
  `OptimalRangeLegend` under the grid, and returns `null` when `rowsOf(days)` is `null` — met: `E13` caught
  returning a non-null element on `focus === null`; JSX and baselines verified in Rounds 1–2
- `WellnessView.tsx` renders `<LoadFocusBars days={data.days} />` directly for `family.id === "load"` without the
  floating `caption` row; Dashboard card unchanged — met: Round 1 `E1` caught restoring the duplicate caption
- Vitest tests lock the card structure (title, day, feedback, three rows in `grid gap-4 lg:grid-cols-3`, no
  `sm:max-w-sm`, legend under grid, no floating duplicate caption) — met: Round 2 `E4`, `E10`, `E11`
- Visual baselines updated via `make visual-accept`, opened and verified visually, and listed under
  `## Visual baselines` in the report — met: both PNGs opened in Round 1 beside BASE and unchanged in `0bf2d353`;
  report listing pending
- `make check`, targeted vitest tests, falsifier `TASK: GO` stamped, `make check-task` green, and
  `make end-task ID=M6.121` — pending: stamp, `check-task`, and `end-task`
### Observations
- Round 1 observations still apply (no `w-full` test assertion; pre-existing clipped top tabs on mobile shot).
### Not reviewed
none

## Round 4 — 454f09fd (NEW ROUND after make land)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I moved `<OptimalRangeLegend />` inside the 3-column grid div in `LoadFocusBars.tsx` on the rebased
tree (`454f09fd`); I expected `LoadFocusBars.test.tsx:103` to catch it, and it failed with
`expect(element).not.toContainElement(element)`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E15 | Diffed `9892f772..0bf2d353` vs `d135de78..454f09fd` excluding PNGs, and inspected `git diff --stat 9892f772..d135de78` | bug class: src/Autonomics/ClientApp/src/ | caught: code/test diff is byte-identical; `M6.120` touched only `AppShell.tsx`, `AppShell.test.tsx`, `pages.spec.ts`, and desktop baselines (nothing in `wellness/`) |
| E16 | Re-applied `E4` (moved `<OptimalRangeLegend />` inside `<div className="grid gap-4 lg:grid-cols-3">` in `LoadFocusBars.tsx:86`) at `454f09fd`; ran `LoadFocusBars.test.tsx` | Done-when 1 | caught: 1 failed at `LoadFocusBars.test.tsx:103` (`expect(grid).not.toContainElement(legend)`) |
| E17 | Ran `npx vitest run src/wellness/LoadFocusBars.test.tsx src/wellness/WellnessView.test.tsx` in lane at `454f09fd` | Done-when 3 | caught: baseline green (`Test Files 2 passed (2)`, `Tests 56 passed (56)`) |
| E18 | Listed all added branch lines in `git diff -U0 d135de78..454f09fd` across both changed `.tsx` files | Done-when 1 | caught: same 5 code branch lines covered (`LoadFocusBars.tsx:25` E6, `:31` E5, `:67` E13; `WellnessView.tsx:298` E1, `:304` E2) |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/wellness-load-desktop-light.png | Regenerated after rebase onto `d135de7` (`M6.120`) and opened beside `d135de7` (plus top crops): M6.120 inline header (`Dashboard..Settings` + `< Last 90 days 08/21/2026 11/18/2026 >`) sits cleanly on one row above the Wellness tabs; M6.121 full-width Load focus card (`Load focus`, `Wed, Nov 18`, `Balanced`, 3-column bar grid `Anaerobic` 25 / `High aerobic` 111 / `Low aerobic` 162, `Optimal range` legend below grid) aligns with the chart cards underneath, no duplicate caption, zero PII | right: combines M6.120 inline header and M6.121 full-width card cleanly with no overlap or clipping |
| pages.spec.ts/wellness-load-mobile-light.png | Opened directly in lane at `454f09fd` (plus top crop): full-width Load focus card at 375 px, `Load focus` left, `Wed, Nov 18` right, `Balanced`, three stacked bars with right-aligned tabular values (`25`, `111`, `162`), `Optimal range` legend underneath, no duplicate caption, zero PII | right: matches mobile chart card framing and stacked layout; clipped top tabs match BASE |
### Outside the change
none
### Done-when
- `LoadFocusBars` renders a full-width card with header, semibold feedback, 3-column grid from `lg`,
  `OptimalRangeLegend` under the grid, and returns `null` when `rowsOf(days)` is `null` — met: `E15` confirms
  identical code diff on `454f09fd`; `E13` and `E16` cover empty state and legend placement
- `WellnessView.tsx` renders `<LoadFocusBars days={data.days} />` directly for `family.id === "load"` without the
  floating `caption` row; Dashboard card unchanged — met: `E15` confirms identical code diff and `M6.120` did not
  touch `wellness/`
- Vitest tests lock the card structure (title, day, feedback, three rows in `grid gap-4 lg:grid-cols-3`, no
  `sm:max-w-sm`, legend under grid, no floating duplicate caption) — met: `E16` caught and `E17` green (56/56)
- Visual baselines updated via `make visual-accept`, opened and verified visually, and listed under
  `## Visual baselines` in the report — met: both PNGs opened at `454f09fd` (desktop beside `d135de7` + top crops);
  report listing pending
- `make check`, targeted vitest tests, falsifier `TASK: GO` stamped, `make check-task` green, and
  `make end-task ID=M6.121` — pending: stamp, `make land`, `check-task`, and `end-task`
### Observations
- Round 1 observations still apply (no `w-full` test assertion; pre-existing clipped top tabs on mobile shot).
### Not reviewed
none
