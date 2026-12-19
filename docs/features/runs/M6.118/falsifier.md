# M6.118 — falsifier

## Round 1 — b3477e07 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I restored `sm:w-72` and single-row `w-24` layout on `LoadFocusBars.tsx`, swapped entries in
`loadCategories.ts`, and mutated each added branch (`LoadFocusBars.tsx:31`, `LoadFocusBars.tsx:40`,
`TrainingSnapshotView.tsx:235`) in the scratch worktree; I expected each mutation to fail the matching Vitest test;
all six mutations were caught by red tests (`LoadFocusBars.test.tsx`, `TrainingSnapshotView.test.tsx`, and
`loadCategories.test.ts`).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Restored `sm:w-72` on `LoadFocusBars.tsx:67` root `<div>` | Done-when 6 (1a) | caught: `LoadFocusBars.test.tsx:75` failed (`not.toHaveClass("sm:w-72")`) |
| E2 | Reverted `LoadFocusRow` to single-row `flex items-center` with `w-24` label | Done-when 6 (1b, 2) | caught: both `LoadFocusBars.test.tsx:80` and `TrainingSnapshotView.test.tsx:296` failed (`toHaveClass("flex-col")`) |
| E3 | Swapped `highAerobic` and `lowAerobic` in `loadCategories.ts:10-11` | Done-when 6 (3) | caught: `loadCategories.test.ts:6` and `TrainingSnapshotView.test.tsx:183` failed |
| E4 | Changed `"no target"` to `"target missing"` at `LoadFocusBars.tsx:31` | fix: LoadFocusBars.tsx:31 | caught: `TrainingSnapshotView.test.tsx:183` failed on `aria-label` |
| E5 | Replaced `<span data-target ...>` with `null` at `LoadFocusBars.tsx:40` | fix: LoadFocusBars.tsx:40 | caught: `LoadFocusBars.test.tsx:44` and `TrainingSnapshotView.test.tsx:185` failed |
| E6 | Replaced `focus.bars.some(...)` guard with always-on legend at `TrainingSnapshotView.tsx:235` | fix: TrainingSnapshotView.tsx:235 | caught: `TrainingSnapshotView.test.tsx:323` failed (`queryByText("Optimal range")`) |
| E7 | Diffed all 24 PNG baselines against `BASE` and inspected contact sheets | gate: visual baselines | caught: all 24 changed in the Load focus region only (50 px desktop, 38 px api-error, 82 px mobile) |
| E8 | Grepped all `loadAerobic*`/`loadAnaerobic`/`LoadFocus*`/`LoadRow`/`sm:w-72` paths | bug class: src/Autonomics/ClientApp/src/ | caught: no other load-focus bar renderer exists beyond `LoadFocusBars.tsx` and `TrainingSnapshotView.tsx` |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/garmin-login-desktop-light.png | Load focus tile behind login shot had ~25 px stub tracks | right: full-width stacked bars with tabular values and Optimal range legend; +50 px height |
| interactions.spec.ts/garmin-login-mobile-light.png | Mobile Load focus tile had horizontal row with legend missing | right: stacked labels, full-width tracks, legend below; +82 px height |
| interactions.spec.ts/strip-day-tags-desktop-light.png | Desktop Load focus tile had ~25 px stub tracks | right: full-width stacked bars with Optimal range legend; +50 px height |
| interactions.spec.ts/strip-day-tags-mobile-light.png | Mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |
| interactions.spec.ts/sync-details-desktop-light.png | Desktop Load focus tile had ~25 px stub tracks | right: full-width stacked bars with Optimal range legend; +50 px height |
| interactions.spec.ts/sync-details-mobile-light.png | Mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |
| pages.spec.ts/dashboard-desktop-dark.png | Dark desktop Load focus tile had ~25 px stub tracks | right: stacked purple/orange/teal tracks fill tile width with legend; +50 px height |
| pages.spec.ts/dashboard-desktop-light.png | Light desktop Load focus tile had ~25 px stub tracks | right: stacked purple/orange/teal tracks fill tile width with legend; +50 px height |
| pages.spec.ts/dashboard-mobile-dark.png | Dark mobile Load focus tile had horizontal row without legend | right: stacked labels above full-width tracks and legend; +82 px height |
| pages.spec.ts/dashboard-mobile-light.png | Light mobile Load focus tile had horizontal row without legend | right: stacked labels above full-width tracks and legend; +82 px height |
| pages.spec.ts/wellness-load-desktop-light.png | Desktop Load balance bars capped at `sm:w-72` beside caption | right: bars wrap below caption across full content width with Optimal range legend |
| pages.spec.ts/wellness-load-mobile-light.png | Mobile Load balance used horizontal rows without legend | right: stacked labels above full-width tracks with Optimal range legend |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | Dark desktop tile had ~25 px stub tracks beside error tile | right: full-width stacked bars and legend; +38 px height matching taller sibling |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | Light desktop tile had ~25 px stub tracks beside error tile | right: full-width stacked bars and legend; +38 px height matching taller sibling |
| scenarios.spec.ts/api-error-dashboard-mobile-dark.png | Dark mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |
| scenarios.spec.ts/api-error-dashboard-mobile-light.png | Light mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | Dark desktop Load focus tile had ~25 px stub tracks | right: full-width stacked bars with Optimal range legend; +50 px height |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | Light desktop Load focus tile had ~25 px stub tracks | right: full-width stacked bars with Optimal range legend; +50 px height |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | Dark mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | Light mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Dark desktop Load focus tile had ~25 px stub tracks | right: full-width stacked bars with Optimal range legend; +50 px height |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Light desktop Load focus tile had ~25 px stub tracks | right: full-width stacked bars with Optimal range legend; +50 px height |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | Dark mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | Light mobile Load focus tile had horizontal row without legend | right: stacked labels, full-width tracks, legend below; +82 px height |

### Outside the change
none

### Done-when
- `git grep -nE 'sm:w-72|w-20|w-24'` on `LoadFocusBars.tsx` and `TrainingSnapshotView.tsx` — met: empty (exit 1)
- `grep -En '#[0-9a-fA-F]{3,6}'` on `LoadFocusBars.tsx` and `TrainingSnapshotView.tsx` — met: empty (exit 1)
- `npx vitest run src/wellness src/dashboard` — met: 10 passed (10), 121 passed (121)
- Red-first test in `LoadFocusBars.test.tsx` — met: test present and E1/E2 mutations both caught
- Red-first test in `TrainingSnapshotView.test.tsx` — met: test present and E2/E6 mutations both caught
- Falsifier experiments (1)-(3) — met: E1, E2, E3 all caught in scratch worktree
- `npm run build` — met: built in 1.58s, 0 errors
- `make visual` after separate baseline commit `b3477e0` — met: 24 expected baselines changed and verified
- `make check` then `make check-task` — pending: `make check-task` and report run after GO

### Observations
- Strongest other reading tested: `WellnessView.tsx` caption layout and `snapshot.ts` `1.15` scale remain untouched as
  explicitly required by Scope and Known traps.
- The `aria-hidden` attribute was moved from the value span to its parent `<div aria-hidden>` in `LoadFocusRow`, which
  remains equivalent for assistive technology because the outer `role="img"` carries the full `aria-label`.
- Scope check clean: commit `593476d` touches only the 4 code/test files; commit `b3477e0` touches only the 24
  visual baselines; zero non-baseline PNGs were added.

### Not reviewed
- `make check-task` and the final task report (run after GO).
- Lower vertical slices of `wellness-load-{desktop,mobile}-light.png` below y=520 (only diff bbox verified as vertical
  shift from the taller Load focus block above).
