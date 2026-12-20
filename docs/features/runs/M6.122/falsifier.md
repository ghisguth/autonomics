# M6.122 — falsifier

## Round 1 — cd95b64e (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated `StepsSection` (`TrainingSnapshotView.tsx:107-108`) to return `null` when `wellness.state`
is `"pending"` and forced `stepsWindow` (`TrainingSnapshotView.tsx:137`) to ignore `range.to !== today`; I expected
`TrainingSnapshotView.test.tsx` to go red; both mutations survived with all tests green (`44 passed` / `17 passed`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Put `xl:grid-cols-5` back in `TrainingSnapshotView.tsx:235` | Done-when 3; fix: `TrainingSnapshotView.tsx:235` | caught: `TrainingSnapshotView.test.tsx` failed (`expected true to be false`) |
| E2 | Added `flex-col` unconditionally to `LoadFocusRow` in `LoadFocusBars.tsx:39` | Done-when 3; fix: `LoadFocusBars.tsx:39` | caught: `LoadFocusBars.test.tsx` and `TrainingSnapshotView.test.tsx` failed (`flex-col` present) |
| E3 | Moved `<StepsSection>` back into its own `Daily steps` tile in `TrainingSnapshotView.tsx:200,298` | Done-when 3; fix: `TrainingSnapshotView.tsx:200` | caught: 6 tests failed in `TrainingSnapshotView.test.tsx` (5 headings, missing `Steps · Nov 5–11`, missing alert) |
| E4 | Ignored `height` prop (hardcoded `h-10 w-full`) in `Sparkline.tsx:17` | Done-when 2; fix: `Sparkline.tsx:10,17` | caught: `Sparkline.test.tsx` and 2 tests in `TrainingSnapshotView.test.tsx` failed (`h-14` missing) |
| E5 | Set `allPending = false` in `TrainingSnapshotView.tsx:138` | Done-when 2; fix: `TrainingSnapshotView.tsx:138,175` | caught: `TrainingSnapshotView.test.tsx` failed (`expected [3] to have length 1`) |
| E6 | Replaced `return pending;` with `return null;` in `StepsSection` (`TrainingSnapshotView.tsx:107-108`) | bug class: `TrainingSnapshotView.tsx:107-108` | escaped: all 44 dashboard tests passed (`src/dashboard/`); `allPending` short-circuits the only pending test |
| E7 | Forced `range.to === today` condition to `true` in `TrainingSnapshotView.tsx:137` | fix: `TrainingSnapshotView.tsx:137` | escaped: all 17 tests in `TrainingSnapshotView.test.tsx` passed; non-today test never checks `Steps ·` window |
| E8 | Ran `grep -c '18rem' dist/assets/*.css` in lane `ClientApp/` | gate: Tailwind 4 container query | caught: `1` match (`@container not (min-width:18rem){...}`) |
| E9 | Measured white pixel bands in `dashboard-desktop-light.png` (1280x1294) via Python PNG parser | Done-when 1; claim check | caught: VO2 max 20 px, Load focus 21 px, Last 7 days 21 px, Acute:chronic **117 px** (y=1108..1225) |
### Findings
1. New `StepsSection` pending branch (`TrainingSnapshotView.tsx:107-108`) has no test: mutating `return pending;` to
   `return null;` passed all 44 dashboard tests — `cd .../ClientApp && npx vitest run src/dashboard/` — smallest fix:
   add a test in `TrainingSnapshotView.test.tsx` with `wellness` pending and `runs`/`strength` ready asserting one
   `Loading…` line in `Last 7 days` while runs/strength remain visible.
2. `stepsWindow` non-today branch (`TrainingSnapshotView.tsx:137`) has no test: forcing the ternary condition to
   `true` passed all 17 tests — `cd .../ClientApp && npx vitest run src/dashboard/TrainingSnapshotView.test.tsx` —
   smallest fix: assert `Steps · Nov 6–12` in the `today: "2026-11-18"` test.
3. Report draft `docs/features/reports/M6.122.md` misdescribes all four `api-error-dashboard-*` baselines as
   `"with wellness alert inside Last 7 days"`: opened `api-error-dashboard-desktop-light.png` and
   `api-error-dashboard-mobile-light.png`, and `Last 7 days` actually shows `"Runs unavailable: Internal Server Error"`
   while VO2 max, Load focus, Acute:chronic, and Steps all show data (`Throttle unavailable` is at the top) — smallest
   fix: correct the four `api-error-dashboard-*` lines in `## Visual baselines`.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| `pages.spec.ts/dashboard-desktop-light.png` | 2x2 grid, one-line Load focus rows, steps in Last 7 days; Acute:chronic has a 117 px blank band above link (brief A+C contradiction) | right: follows prescribed A/B/C with no PII; 117 px band disclosed for owner OK |
| `pages.spec.ts/dashboard-mobile-light.png` | Four stacked tiles, one-line Load focus rows, compact steps strip in Last 7 days with 3 links on one row | right: clean spacing, readable rows, no PII |
| `pages.spec.ts/wellness-load-desktop-light.png` | Three one-line Load focus rows side-by-side inside M6.121 card | right: compact one-line rows with legend below, no PII |
| `pages.spec.ts/wellness-load-mobile-light.png` | Three stacked one-line Load focus rows inside M6.121 card | right: clean alignment, generous tracks, no PII |
| `pages.spec.ts/dashboard-desktop-dark.png` | Dark theme 2x2 grid, one-line Load focus rows, steps in Last 7 days | right: legible contrast, matching A/B/C layout, no PII |
| `pages.spec.ts/dashboard-wrapped-desktop-light.png` | 2x2 grid below wrapped header, one-line Load focus rows, steps in Last 7 days | right: clean layout, no overlap, no PII |
| `interactions.spec.ts/garmin-login-desktop-light.png` | Dimmed 2x2 dashboard backdrop behind Login modal | right: modal unobstructed, backdrop reflects new layout |
| `interactions.spec.ts/strip-day-tags-desktop-light.png` | 2x2 dashboard backdrop below day-tag chips | right: clean spacing, no overlap |
| `interactions.spec.ts/sync-details-desktop-light.png` | Dimmed 2x2 dashboard backdrop behind Last sync sheet | right: sheet unobstructed, backdrop reflects new layout |
| `scenarios.spec.ts/api-error-dashboard-desktop-light.png` | Throttle error banner + `Runs unavailable` alert inside Last 7 days; wellness & steps render | right: pixels clean (report text is wrong; see Finding 3) |
| `scenarios.spec.ts/api-error-dashboard-mobile-light.png` | Mobile throttle error banner + `Runs unavailable` alert inside Last 7 days; steps render | right: pixels clean (report text is wrong; see Finding 3) |
| `scenarios.spec.ts/empty-dashboard-desktop-light.png` | 2x2 empty tiles with `No step goals in the last 7 days` inside Last 7 days | right: clean empty state |
| `scenarios.spec.ts/empty-dashboard-mobile-light.png` | Stacked empty tiles with `No step goals in the last 7 days` inside Last 7 days | right: clean empty state |
| `scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png` | Expired banner above 2x2 dashboard | right: clean spacing, no overlap |
| `scenarios.spec.ts/offline-dashboard-desktop-light.png` | Offline banner above 2x2 dashboard | right: clean spacing, no overlap |
| `scenarios.spec.ts/red-day-dashboard-desktop-light.png` | Condition Red banner above 2x2 dashboard | right: clean spacing, no overlap |
### Outside the change
none
### Done-when
- Report states `dashboard` desktop-light at Base vs after — met: matches independent comparison (`60c6f668` vs HEAD)
- Vitest tests red-first and passing — NOT met: Findings 1 and 2 (`StepsSection` pending and `stepsWindow` non-today)
- Falsifier experiments (3 required) — met: E1, E2, E3 all caught cleanly in `falsify-M6.122`
- `make visual` green and 4 named PNGs opened — NOT met: report misdescribes `api-error-dashboard-*` (Finding 3);
  all four named images opened (`dashboard-desktop-light.png`, `dashboard-mobile-light.png`,
  `wellness-load-desktop-light.png`, `wellness-load-mobile-light.png`)
- Owner OK on four named baselines before `make end-task` — pending: owner must also decide on the 117 px band
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- **Evaluation of the disclosed 117 px `Acute:chronic` band (brief A vs C):** Independently measured at 117 px
  (y=1108..1225 in `dashboard-desktop-light.png`, vs 20 px VO2 max, 21 px Load focus, 21 px Last 7 days). Designs A
  (stack Daily steps inside Last 7 days) and C (both sparklines fixed at `h-14`, `flex-1` + `mt-auto` links)
  mathematically force that 96 px height delta, so the 24 px ceiling cannot be met without violating A or C. This is
  **not** a code NO-GO against the implementer; disclosing it for the owner's mandatory image review is right, and
  the owner should explicitly accept or amend the brief before `make end-task`.
- **Strongest other reading of `117 px` band:** Under a strict reading of the 24 px ceiling ("no tile shows a blank
  band above its link taller than about 24 px"), the brief's visual promise is unmet by 93 px and needs a brief
  amendment (e.g., taller `Acute:chronic` sparkline, side-by-side Last 7 days sub-layout, or explicit waiver).
- In `LoadFocusBars.tsx:81`, `@container` sits on the 3-column `grid`, so at `lg` the container is ~1100 px wide
  while each column is ~350 px (still > 288 px / `18rem` at 1024 px+, where 896/3 ≈ 298 px). Matches the brief's
  exact instruction ("`@container` on the rows' wrapper").
### Not reviewed
- Remaining 17 sibling baseline PNGs (dark/mobile variants of `garmin-login`, `strip-day-tags`, `sync-details`,
  `dashboard-mobile-dark`, `api-error-dashboard-*-dark`, `empty-dashboard-*-dark`, `garmin-expired-*` except
  desktop-light, `offline-*` except desktop-light, `red-day-*` except desktop-light) due to round tool budget.
- Moved unchanged branches `TrainingSnapshotView.tsx:111,116,180,186,187,193,221` and `LoadFocusBars.tsx:45` were not
  individually mutated in this round.

## Round 2 — fc0ff04f (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E6 (`TrainingSnapshotView.tsx:107-108` -> `return null;`) and E7
(`TrainingSnapshotView.tsx:137` -> `true`) in `falsify-M6.122` at `fc0ff04f`; I expected both to fail now; both
failed (`1 failed | 17 passed (18)` in each run), and Finding 3 is fixed in `docs/features/reports/M6.122.md`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E6 | Re-applied `return null;` in `StepsSection` (`TrainingSnapshotView.tsx:107-108`) | bug class: `TrainingSnapshotView.tsx:107-108` | caught: `shows loading in the steps section while runs and strength keep standing...` failed |
| E7 | Re-applied `true ? ... : week` in `WeekTile` (`TrainingSnapshotView.tsx:137`) | fix: `TrainingSnapshotView.tsx:137` | caught: `names the day instead of Today...` failed (missing `Steps · Nov 6–12`) |
| E8 | Read `docs/features/reports/M6.122.md` lines 74–77 (`api-error-dashboard-*`) | Done-when 4; report accuracy | caught: all four lines now say `Runs unavailable alert in Last 7 days, steps render.` |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| `pages.spec.ts/dashboard-desktop-light.png` | Unchanged from Round 1; 2x2 grid, one-line rows, 117 px Acute:chronic band disclosed | right: follows A/B/C with no PII; owner OK pending before `make end-task` |
| `pages.spec.ts/dashboard-mobile-light.png` | Unchanged from Round 1; stacked tiles, one-line rows, steps strip | right: clean layout, no PII |
| `pages.spec.ts/wellness-load-desktop-light.png` | Unchanged from Round 1; one-line Load focus rows in M6.121 card | right: clean layout, no PII |
| `pages.spec.ts/wellness-load-mobile-light.png` | Unchanged from Round 1; one-line Load focus rows in M6.121 card | right: clean layout, no PII |
### Outside the change
none
### Done-when
- Report states `dashboard` desktop-light at Base vs after — met: matches `60c6f668` vs HEAD
- Vitest tests red-first and passing — met: E1–E7 all caught cleanly (`18/18` green in lane)
- Falsifier experiments (3 required) — met: E1, E2, E3 caught in Round 1; E6, E7 caught in Round 2
- `make visual` green and 4 named PNGs opened — met: report `api-error-dashboard-*` fixed; all four named images
  opened (`dashboard-desktop-light.png`, `dashboard-mobile-light.png`, `wellness-load-desktop-light.png`,
  `wellness-load-mobile-light.png`)
- Owner OK on four named baselines before `make end-task` — pending: owner must approve images and 117 px band
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- Disclosed 117 px `Acute:chronic` band in `dashboard-desktop-light.png` stems from brief Designs A + C together;
  keep it flagged in `## Found, not fixed` so the owner explicitly accepts or amends the brief before `make end-task`.
### Not reviewed
- Remaining 17 sibling baseline PNGs and moved unchanged branches `TrainingSnapshotView.tsx:111,116,180,186,187,193,221`
  and `LoadFocusBars.tsx:45` carried forward from Round 1 (no production or PNG changes in `cd95b64e..fc0ff04f`).

## Round 3 — fc0ff04f (stamp-completeness pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated all 9 remaining changed branch lines in `falsify-M6.122` at `fc0ff04f` and opened all 17
remaining changed baseline PNGs; I expected every branch to be caught; 7 were caught and 2 escaped
(`TrainingSnapshotView.tsx:187` `Nothing logged` and `TrainingSnapshotView.tsx:193` `activity.detail === null`, both
passed `18/18` in `TrainingSnapshotView.test.tsx`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Replaced `failed("Daily steps", ...)` with `null` at `TrainingSnapshotView.tsx:111` | fix: `TrainingSnapshotView.tsx:111` | caught: `shows a wellness error...` failed (missing alert in Last 7 days) |
| E2 | Replaced `No step goals` fallback with `null` at `TrainingSnapshotView.tsx:116` | fix: `TrainingSnapshotView.tsx:116` | caught: `says so inside Last 7 days when the last seven days carry no step goals` failed |
| E3 | Replaced `allPending` condition with `false` at `TrainingSnapshotView.tsx:175` | fix: `TrainingSnapshotView.tsx:175` | caught: `says it is loading, one line per tile` failed (got 3 instead of 1) |
| E4 | Replaced `nothing` condition with `false` at `TrainingSnapshotView.tsx:180` | fix: `TrainingSnapshotView.tsx:180` | caught: `shows each empty state beside the filled tile it replaces` failed |
| E5 | Replaced `range.to === today` with `false` at `TrainingSnapshotView.tsx:186` | fix: `TrainingSnapshotView.tsx:186` | caught: `counts the last 7 days and lists the activities of the range end under Today` failed |
| E6 | Replaced `<p>Nothing logged</p>` with `null` at `TrainingSnapshotView.tsx:187` | fix: `TrainingSnapshotView.tsx:187` | escaped: all 18 tests in `TrainingSnapshotView.test.tsx` passed |
| E7 | Replaced `activity.detail === null` with `false` at `TrainingSnapshotView.tsx:193` | fix: `TrainingSnapshotView.tsx:193` | escaped: all 18 tests in `TrainingSnapshotView.test.tsx` passed |
| E8 | Swapped `bg-good` and `bg-bad` at `TrainingSnapshotView.tsx:221` | fix: `TrainingSnapshotView.tsx:221` | caught: `shows the steps section inside Last 7 days...` failed (`missed`/`met` inverted) |
| E9 | Replaced `<span data-target ... />` with `null` at `LoadFocusBars.tsx:45` | fix: `LoadFocusBars.tsx:45` | caught: 2 tests in `LoadFocusBars.test.tsx` and 1 in `TrainingSnapshotView.test.tsx` failed |
### Findings
1. `TrainingSnapshotView.tsx:187` (`Nothing logged` empty-day branch inside `WeekTile`) escaped mutation to `null` —
   `cd .../ClientApp && npx vitest run src/dashboard/TrainingSnapshotView.test.tsx` passed `18/18` — smallest fix:
   assert `Nothing logged` in the `keeps the strength half standing when the runs read fails` test or a case where
   runs/strength exist in the 7-day window but none on `range.to`.
2. `TrainingSnapshotView.tsx:193` (`activity.detail === null` branch inside `WeekTile`) escaped mutation to `false`
   (`"${activity.name} · null"`) — `cd .../ClientApp && npx vitest run src/dashboard/TrainingSnapshotView.test.tsx`
   passed `18/18` — smallest fix: assert the `<li>` text in `shows a dash with its reason when no session has sets`
   (which already passes `sets: null` on `2026-11-12`) reads `"Full Body A"` without `" · "`.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| `interactions.spec.ts/garmin-login-mobile-light.png` | Mobile dashboard backdrop behind Login dialog | right: dialog unobstructed, 4 stacked tiles, one-line rows, no PII |
| `interactions.spec.ts/strip-day-tags-mobile-light.png` | Mobile dashboard backdrop below day-tag chips | right: clean spacing, one-line rows, steps strip, no PII |
| `interactions.spec.ts/sync-details-mobile-light.png` | Mobile dashboard backdrop behind Last sync sheet | right: sheet unobstructed, 4 stacked tiles, no PII |
| `pages.spec.ts/dashboard-mobile-dark.png` | Mobile dark 4 stacked tiles, one-line rows, steps in Last 7 days | right: legible contrast, no overlap, no PII |
| `scenarios.spec.ts/api-error-dashboard-desktop-dark.png` | Dark 2x2 grid; `Runs unavailable` alert in Last 7 days, steps render | right: matches fixed report, no PII |
| `scenarios.spec.ts/api-error-dashboard-mobile-dark.png` | Dark mobile stacked; `Runs unavailable` alert in Last 7 days, steps render | right: matches fixed report, no PII |
| `scenarios.spec.ts/empty-dashboard-desktop-dark.png` | Dark 2x2 empty tiles, `No step goals` in Last 7 days | right: clean empty state, no PII |
| `scenarios.spec.ts/empty-dashboard-mobile-dark.png` | Dark mobile stacked empty tiles, `No step goals` in Last 7 days | right: clean empty state, no PII |
| `scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png` | Dark expired banner above 2x2 dashboard | right: clean layout, no PII |
| `scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png` | Dark mobile expired banner above stacked tiles | right: clean layout, no PII |
| `scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png` | Light mobile expired banner above stacked tiles | right: clean layout, no PII |
| `scenarios.spec.ts/offline-dashboard-desktop-dark.png` | Dark offline banner above 2x2 dashboard | right: clean layout, no PII |
| `scenarios.spec.ts/offline-dashboard-mobile-dark.png` | Dark mobile offline banner above stacked tiles | right: clean layout, no PII |
| `scenarios.spec.ts/offline-dashboard-mobile-light.png` | Light mobile offline banner above stacked tiles | right: clean layout, no PII |
| `scenarios.spec.ts/red-day-dashboard-desktop-dark.png` | Dark Condition Red banner above 2x2 dashboard | right: clean layout, no PII |
| `scenarios.spec.ts/red-day-dashboard-mobile-dark.png` | Dark mobile Condition Red banner above stacked tiles | right: clean layout, no PII |
| `scenarios.spec.ts/red-day-dashboard-mobile-light.png` | Light mobile Condition Red banner above stacked tiles | right: clean layout, no PII |
### Outside the change
none
### Done-when
- Report states `dashboard` desktop-light at Base vs after — met: matches `60c6f668` vs HEAD
- Vitest tests red-first and passing — met: all new tests pass (`18/18` in lane); two moved branches need tests
- Falsifier experiments (3 required) — met: E1–E3 caught in Round 1; all 9 remaining lines tested in Round 3
- `make visual` green and 4 named PNGs opened — met: all 33 changed baselines opened across Rounds 1 and 3,
  including `dashboard-desktop-light.png`, `dashboard-mobile-light.png`, `wellness-load-desktop-light.png`,
  `wellness-load-mobile-light.png`
- Owner OK on four named baselines before `make end-task` — pending: owner must approve images and 117 px band
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- All 33 changed baseline PNGs have now been inspected (16 in Round 1, 17 in Round 3) with zero PII.
- Findings 1 and 2 are moved unchanged branches from Base inside `WeekTile` that entered the diff when `StepsSection`
  moved into `Last 7 days`.
### Not reviewed
none

## Round 4 — 384339b0 (re-check of round 3)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the `TrainingSnapshotView.tsx:187` (`Nothing logged` -> `null`) and
`TrainingSnapshotView.tsx:193` (`activity.detail === null` -> `false`) mutations in `falsify-M6.122` at `384339b0`;
I expected both to fail now; both failed (`2 failed | 17 passed (19)`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Replaced `<p>Nothing logged</p>` with `null` at `TrainingSnapshotView.tsx:187` | bug class: `TrainingSnapshotView.tsx:187` | caught: `says Nothing logged on the range end...` failed |
| E2 | Replaced `activity.detail === null` with `false` at `TrainingSnapshotView.tsx:193` | bug class: `TrainingSnapshotView.tsx:193` | caught: `shows a dash with its reason...` failed (`Full Body A · null`) |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| `pages.spec.ts/dashboard-desktop-light.png` | Unchanged from Round 1; 2x2 grid, one-line rows, 117 px Acute:chronic band disclosed | right: follows A/B/C with no PII; owner OK pending before `make end-task` |
| `pages.spec.ts/dashboard-mobile-light.png` | Unchanged from Round 1; stacked tiles, one-line rows, steps strip | right: clean layout, no PII |
| `pages.spec.ts/wellness-load-desktop-light.png` | Unchanged from Round 1; one-line Load focus rows in M6.121 card | right: clean layout, no PII |
| `pages.spec.ts/wellness-load-mobile-light.png` | Unchanged from Round 1; one-line Load focus rows in M6.121 card | right: clean layout, no PII |
### Outside the change
none
### Done-when
- Report states `dashboard` desktop-light at Base vs after — met: matches `60c6f668` vs HEAD
- Vitest tests red-first and passing — met: all changed branch lines caught across Rounds 1–4 (`19/19` green in lane)
- Falsifier experiments (3 required) — met: E1–E3 caught in Round 1; all remaining lines caught by Round 4
- `make visual` green and 4 named PNGs opened — met: all 33 changed baselines verified across Rounds 1 and 3,
  including `dashboard-desktop-light.png`, `dashboard-mobile-light.png`, `wellness-load-desktop-light.png`,
  `wellness-load-mobile-light.png`
- Owner OK on four named baselines before `make end-task` — pending: owner must approve images and 117 px band
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- Disclosed 117 px `Acute:chronic` band in `dashboard-desktop-light.png` stems from brief Designs A + C together;
  keep it flagged in `## Found, not fixed` so the owner explicitly accepts or amends the brief before `make end-task`.
### Not reviewed
none

## Round 5 — 69be2088 (re-check after owner-directed rework on main)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I changed `allPending` at `TrainingSnapshotView.tsx:108` from `&&` to `||` in `falsify-M6.122`; I
expected a test to go red, because then a pending runs read hides a ready strength line; all 13 tests passed.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Put `xl:grid-cols-5` back in place of `xl:grid-cols-4` at `TrainingSnapshotView.tsx:189` | Done-when 3; fix: `TrainingSnapshotView.tsx:189` | caught: `is one section of four tiles...` failed (`1 failed / 12 passed`) |
| E2 | Re-added the `Steps trend` link to `WeekTile` (`TrainingSnapshotView.tsx:175`), ran `npx vitest run src/dashboard` | Done-when 3; fix: `TrainingSnapshotView.tsx:173-176` | escaped: `37 passed`; vitest has no guard of the owner's steps removal (see E3) |
| E3 | Same mutation as E2, `make visual ONLY=' dashboard'`; control at HEAD with no mutation: `25 passed` | gate: visual dashboard | caught: every dashboard shot failed (desktop, mobile, scenarios) |
| E4 | Made `LoadFocusRow` `flex flex-col` with no condition (`LoadFocusBars.tsx:39`) | Done-when 3; fix: `LoadFocusBars.tsx:39` | caught: 2 failed in `LoadFocusBars.test.tsx` and `TrainingSnapshotView.test.tsx` |
| E5 | Dropped `md:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]` from the card (`LoadFocusBars.tsx:73`) | fix: `LoadFocusBars.tsx:73` | caught: `renders a full-width card...` failed (`1 failed / 80 passed`) |
| E6 | Dropped `appearance: none` from the select rule (`index.css:103`), `make visual` on dashboard, settings, activity-run | gate: visual select chevron | caught: `15 failed / 14 passed` (dashboard, settings, activity shots) |
| E7 | `&&` to `||` in `allPending` (`TrainingSnapshotView.tsx:108`) | bug class: `TrainingSnapshotView.tsx:108` | escaped: `13 passed`; no test has one read pending and the other ready |
### Findings
1. `TrainingSnapshotView.tsx:108` (`allPending = runs.state === "pending" && strength.state === "pending"`, rewritten
   in 17fdfa3) passes every test as `||`. With `||`, a pending runs read hides a ready strength line behind one
   `Loading…`. The brief says the runs and strength lines keep their own loading state. Shown by:
   `cd .../ClientApp && npx vitest run src/dashboard/TrainingSnapshotView.test.tsx`
   with the mutation: `13 passed`. Smallest fix: a test with `runs: { state: "pending" }` and strength ready. It
   asserts one `Loading…` in Last 7 days and the `2 sessions · 30 sets` line. Mirror it with strength pending.
### Baselines
Opened this round: `dashboard-desktop-light` (against `d135de78`), `dashboard-mobile-light`,
`wellness-load-desktop-light` (against `d135de78`), `wellness-load-mobile-light`, `settings-desktop-light`,
`empty-dashboard-desktop-light`, `activity-run-desktop-light`, `dashboard-wrapped-desktop-light`. The rest are
judged from the earlier rounds and their small byte diffs (header chevron only); see Not reviewed.

| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| `pages.spec.ts/dashboard-desktop-light.png` | Four tiles in one row at 1280, one-line Load focus rows, no steps; select chevron has room to the border | right: owner's xl:4 and no steps; links level; Last 7 days band about 30 px |
| `pages.spec.ts/dashboard-desktop-dark.png` | Same layout as desktop-light, dark | right: same change as desktop-light (layout, chevron) |
| `pages.spec.ts/dashboard-mobile-light.png` | Four stacked tiles, one-line rows, Last 7 days ends with All runs, All strength | right: no steps, rows one line at 343 px, no PII |
| `pages.spec.ts/dashboard-mobile-dark.png` | Same as mobile-light, dark | right: same change as mobile-light |
| `pages.spec.ts/dashboard-wrapped-desktop-light.png` | 960 px: 2 x 2 tiles, range controls wrapped under tabs, chevron inside the select | right: sm:2 below xl, rows one line, links level per row |
| `pages.spec.ts/wellness-load-desktop-light.png` | Load focus card in two columns: title, day, Balanced left; three one-line rows and legend right | right: owner's 71ca0d2 layout; rows w-20 labels; no PII |
| `pages.spec.ts/wellness-load-mobile-light.png` | Card single column: title and day row, Balanced, one-line rows, legend | right: no stacking at phone width, no overflow |
| `pages.spec.ts/settings-desktop-light.png` | HR zones Method select with SVG chevron and right padding | right: one chevron, clear of the border |
| `pages.spec.ts/settings-desktop-dark.png` | Same select, dark | right: chevron change only |
| `interactions.spec.ts/activity-run-desktop-light.png` | Drawer Workout type select with SVG chevron | right: one chevron, text not clipped |
| `interactions.spec.ts/activity-run-mobile-light.png` | Drawer Workout type select, mobile | right: chevron change only |
| `interactions.spec.ts/activity-strength-desktop-light.png` | Strength drawer behind header select | right: header chevron change only |
| `interactions.spec.ts/garmin-login-desktop-light.png` | Dashboard backdrop: four tiles, no steps | right: same dashboard change behind the dialog |
| `interactions.spec.ts/garmin-login-mobile-light.png` | Mobile dashboard backdrop, no steps | right: same dashboard change |
| `interactions.spec.ts/strip-day-tags-desktop-light.png` | Dashboard below the tag chips, four tiles | right: same dashboard change |
| `interactions.spec.ts/strip-day-tags-mobile-light.png` | Mobile dashboard below the tag chips | right: same dashboard change |
| `interactions.spec.ts/sync-details-desktop-light.png` | Dashboard behind the sync sheet | right: same dashboard change |
| `interactions.spec.ts/sync-details-mobile-light.png` | Mobile dashboard behind the sync sheet | right: same dashboard change |
| `pages.spec.ts/body-desktop-dark.png` | Header range select chevron | right: chevron-only diff (bytes within 50) |
| `pages.spec.ts/body-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/body-tape-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/runs-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/runs-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/strength-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/strength-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/summary-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/summary-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-acclimation-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-activity-desktop-light.png` | Header range select chevron; steps chart kept on Wellness | right: chevron-only diff |
| `pages.spec.ts/wellness-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-recovery-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-sleep-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-vitals-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/api-error-dashboard-desktop-dark.png` | Error alerts in four tiles, no steps | right: same dashboard change |
| `scenarios.spec.ts/api-error-dashboard-desktop-light.png` | Error alerts in four tiles, no steps | right: same dashboard change |
| `scenarios.spec.ts/api-error-dashboard-mobile-dark.png` | Error alerts, stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/api-error-dashboard-mobile-light.png` | Error alerts, stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/api-error-runs-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/api-error-runs-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-body-tape-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-dashboard-desktop-dark.png` | Empty texts in four tiles, no `No step goals` | right: same as desktop-light |
| `scenarios.spec.ts/empty-dashboard-desktop-light.png` | Four empty tiles in one row, links level | right: empty state clean, steps text gone |
| `scenarios.spec.ts/empty-dashboard-mobile-dark.png` | Stacked empty tiles | right: same dashboard change |
| `scenarios.spec.ts/empty-dashboard-mobile-light.png` | Stacked empty tiles | right: same dashboard change |
| `scenarios.spec.ts/empty-summary-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-summary-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-wellness-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-wellness-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png` | Expired banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png` | Expired banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png` | Expired banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png` | Expired banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-desktop-dark.png` | Offline banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-desktop-light.png` | Offline banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-mobile-dark.png` | Offline banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-mobile-light.png` | Offline banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-desktop-dark.png` | Condition Red banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-desktop-light.png` | Condition Red banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-mobile-dark.png` | Condition Red banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-mobile-light.png` | Condition Red banner above stacked tiles | right: same dashboard change |
### Outside the change
none
### Done-when
Owner directions of 2026-12-19 (17fdfa3, 7d63164, 71ca0d2, 69f3d53, 69be208) override the brief where they differ.
They drop the steps section and `Steps trend`, add `xl:grid-cols-4`, set labels to w-20, values to w-8, the stack
threshold to 12rem and sparklines to h-16, and make the Wellness card two columns. These are recorded, not counted
as violations.
- Report states the `dashboard` desktop-light baseline at Base and after — met: `docs/features/reports/M6.122.md`
- Vitest tests red first and passing — met: E1, E4, E5 red on mutation; `13/13` and `20/20` green at HEAD
- Falsifier experiments (3 required) — met: xl:5 back (E1) and unconditional flex-col (E4) caught. The steps
  experiment is moot after 17fdfa3. Re-adding steps is caught by `make visual` (E3), not by vitest (E2)
- `make visual` green, every changed baseline listed, four images opened — met: control `25 passed` on the dashboard
  shots; all 61 changed baselines are named in the report; the four named PNGs were opened this round
- Owner OK on the four baselines before `make end-task` — pending: the owner's words for this rework
- `make check` then `make check-task` green — met: the check-task log at 69be208 is green, as the caller states
### Observations
- The test title `is one section of four tiles, in a grid that is one column then two with no xl column class` now
  asserts `xl:grid-cols-4`; the title is stale.
- `select:not([multiple])` is unlayered and covers all four selects: RangePicker, ActivityDrawerView, the two in
  RunRulesEditorView, and HrZonesSectionView. Its `padding-right: 2rem` beats `px-2`, and `bg-surface` sets only
  `background-color`, so the chevron survives. A disabled drawer select still shows the chevron.
- In `dashboard-desktop-light`, Last 7 days has about 30 px between `Long easy · 12.9 km` and its links. That is a
  little over the brief's 24 px, and the four-in-a-row layout is the owner's choice.
### Not reviewed
- Of the 61 changed baselines, 8 were opened this round. The rest were judged by class: chevron-only by byte delta,
  dashboard by the opened siblings. Rounds 1 and 3 opened the dashboard-family shots at their lane state.
- Hit the 40-call cap before re-mutating the branch lines at their shifted numbers. Rounds 1 to 4 caught them at the
  lane's numbers, but 17fdfa3 moved them: `TrainingSnapshotView.tsx:145,150,156,157,163` and
  `LoadFocusBars.tsx:25,31,67`. The next round re-runs them at HEAD numbers.

## Round 6 — 26a9106d (re-check of round 5)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the round 5 mutant (`&&` to `||` at `TrainingSnapshotView.tsx:108`) in `falsify-M6.122` at
`26a9106d`; I expected the new half-pending tests to go red; both failed (`2 failed / 16 passed`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `&&` to `||` in `allPending` (`TrainingSnapshotView.tsx:108`) | bug class: `TrainingSnapshotView.tsx:108` | caught: `keeps the strength line while only the runs read is pending...` and its strength twin failed |
| E2 | `allPending ?` to `false ?` (`TrainingSnapshotView.tsx:145`) | fix: `TrainingSnapshotView.tsx:145` | caught: `says it is loading, one line per tile` failed |
| E3 | `nothing ?` to `false ?` (`TrainingSnapshotView.tsx:150`) | fix: `TrainingSnapshotView.tsx:150` | caught: `shows each empty state beside the filled tile it replaces` failed |
| E4 | `range.to === today` to `true` (`TrainingSnapshotView.tsx:156`) | fix: `TrainingSnapshotView.tsx:156` | caught: `names the day instead of Today when the range does not end today...` failed |
| E5 | `activities.length === 0` to `false` (`TrainingSnapshotView.tsx:157`) | fix: `TrainingSnapshotView.tsx:157` | caught: `says Nothing logged on the range end...` failed |
| E6 | `activity.detail === null` to `false` (`TrainingSnapshotView.tsx:163`) | fix: `TrainingSnapshotView.tsx:163` | caught: `shows a dash with its reason when no session has sets` failed |
| E7 | `if (latest === null || ...)` to `if (false as boolean)` (`LoadFocusBars.tsx:25`) | fix: `LoadFocusBars.tsx:25` | caught: 4 failed in `src/wellness` (LoadFocusBars and WellnessView load tests) |
| E8 | `rows.length === candidates.length` to `rows.length > 0` (`LoadFocusBars.tsx:31`) | fix: `LoadFocusBars.tsx:31` | caught: `reads the latest day that has a load focus and draws nothing without a value` failed |
| E9 | `return null` to `<p>No load focus</p>` when `focus === null` (`LoadFocusBars.tsx:67`) | fix: `LoadFocusBars.tsx:67` | caught: `reads the latest day ... draws nothing without a value` failed |
| E10 | Re-added the `Steps trend` link to `WeekTile` (`TrainingSnapshotView.tsx:173-176`) | Done-when 3; fix: `TrainingSnapshotView.tsx:173-176` | caught: `has no steps in the Dashboard...` failed (round 5 E2 escaped in vitest) |
| E11 | `family.id === "load" ? null` to `false ? null` (`WellnessView.tsx:298`) | fix: `WellnessView.tsx:298` | equivalent: `caption` is read only in the non-load arm of line 304, so its load value is never rendered |
| E12 | `family.id === "load" ?` to `false ?` (`WellnessView.tsx:304`) | fix: `WellnessView.tsx:304` | caught: `renders the load focus card with the latest day's feedback...` failed |
### Findings
none
### Baselines
No baseline changed since `69be2088` (26a9106 touches only `TrainingSnapshotView.test.tsx`); round 5 rows carried
forward.

| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| `pages.spec.ts/dashboard-desktop-light.png` | Four tiles in one row at 1280, one-line Load focus rows, no steps; select chevron has room to the border | right: owner's xl:4 and no steps; links level; Last 7 days band about 30 px |
| `pages.spec.ts/dashboard-desktop-dark.png` | Same layout as desktop-light, dark | right: same change as desktop-light (layout, chevron) |
| `pages.spec.ts/dashboard-mobile-light.png` | Four stacked tiles, one-line rows, Last 7 days ends with All runs, All strength | right: no steps, rows one line at 343 px, no PII |
| `pages.spec.ts/dashboard-mobile-dark.png` | Same as mobile-light, dark | right: same change as mobile-light |
| `pages.spec.ts/dashboard-wrapped-desktop-light.png` | 960 px: 2 x 2 tiles, range controls wrapped under tabs, chevron inside the select | right: sm:2 below xl, rows one line, links level per row |
| `pages.spec.ts/wellness-load-desktop-light.png` | Load focus card in two columns: title, day, Balanced left; three one-line rows and legend right | right: owner's 71ca0d2 layout; rows w-20 labels; no PII |
| `pages.spec.ts/wellness-load-mobile-light.png` | Card single column: title and day row, Balanced, one-line rows, legend | right: no stacking at phone width, no overflow |
| `pages.spec.ts/settings-desktop-light.png` | HR zones Method select with SVG chevron and right padding | right: one chevron, clear of the border |
| `pages.spec.ts/settings-desktop-dark.png` | Same select, dark | right: chevron change only |
| `interactions.spec.ts/activity-run-desktop-light.png` | Drawer Workout type select with SVG chevron | right: one chevron, text not clipped |
| `interactions.spec.ts/activity-run-mobile-light.png` | Drawer Workout type select, mobile | right: chevron change only |
| `interactions.spec.ts/activity-strength-desktop-light.png` | Strength drawer behind header select | right: header chevron change only |
| `interactions.spec.ts/garmin-login-desktop-light.png` | Dashboard backdrop: four tiles, no steps | right: same dashboard change behind the dialog |
| `interactions.spec.ts/garmin-login-mobile-light.png` | Mobile dashboard backdrop, no steps | right: same dashboard change |
| `interactions.spec.ts/strip-day-tags-desktop-light.png` | Dashboard below the tag chips, four tiles | right: same dashboard change |
| `interactions.spec.ts/strip-day-tags-mobile-light.png` | Mobile dashboard below the tag chips | right: same dashboard change |
| `interactions.spec.ts/sync-details-desktop-light.png` | Dashboard behind the sync sheet | right: same dashboard change |
| `interactions.spec.ts/sync-details-mobile-light.png` | Mobile dashboard behind the sync sheet | right: same dashboard change |
| `pages.spec.ts/body-desktop-dark.png` | Header range select chevron | right: chevron-only diff (bytes within 50) |
| `pages.spec.ts/body-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/body-tape-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/runs-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/runs-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/strength-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/strength-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/summary-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/summary-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-acclimation-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-activity-desktop-light.png` | Header range select chevron; steps chart kept on Wellness | right: chevron-only diff |
| `pages.spec.ts/wellness-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-recovery-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-sleep-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `pages.spec.ts/wellness-vitals-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/api-error-dashboard-desktop-dark.png` | Error alerts in four tiles, no steps | right: same dashboard change |
| `scenarios.spec.ts/api-error-dashboard-desktop-light.png` | Error alerts in four tiles, no steps | right: same dashboard change |
| `scenarios.spec.ts/api-error-dashboard-mobile-dark.png` | Error alerts, stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/api-error-dashboard-mobile-light.png` | Error alerts, stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/api-error-runs-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/api-error-runs-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-body-tape-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-dashboard-desktop-dark.png` | Empty texts in four tiles, no `No step goals` | right: same as desktop-light |
| `scenarios.spec.ts/empty-dashboard-desktop-light.png` | Four empty tiles in one row, links level | right: empty state clean, steps text gone |
| `scenarios.spec.ts/empty-dashboard-mobile-dark.png` | Stacked empty tiles | right: same dashboard change |
| `scenarios.spec.ts/empty-dashboard-mobile-light.png` | Stacked empty tiles | right: same dashboard change |
| `scenarios.spec.ts/empty-summary-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-summary-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-wellness-desktop-dark.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/empty-wellness-desktop-light.png` | Header range select chevron | right: chevron-only diff |
| `scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png` | Expired banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png` | Expired banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png` | Expired banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png` | Expired banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-desktop-dark.png` | Offline banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-desktop-light.png` | Offline banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-mobile-dark.png` | Offline banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/offline-dashboard-mobile-light.png` | Offline banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-desktop-dark.png` | Condition Red banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-desktop-light.png` | Condition Red banner above four tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-mobile-dark.png` | Condition Red banner above stacked tiles | right: same dashboard change |
| `scenarios.spec.ts/red-day-dashboard-mobile-light.png` | Condition Red banner above stacked tiles | right: same dashboard change |
### Outside the change
none
### Done-when
Owner directions of 2026-12-19 (17fdfa3, 7d63164, 71ca0d2, 69f3d53, 69be208) override the brief where they differ;
recorded in round 5, not counted as violations.
- Report states the `dashboard` desktop-light baseline at Base and after — met: `docs/features/reports/M6.122.md`
- Vitest tests red first and passing — met: E1 to E10 red on mutation; `npx vitest run src/dashboard` `42 passed`
  at HEAD
- Falsifier experiments (3 required) — met: xl:5 back and unconditional flex-col caught in round 5; re-added steps
  now caught by vitest (E10) and by `make visual` (round 5 E3)
- `make visual` green, every changed baseline listed, four images opened — met: round 5 control `25 passed`, all 61
  baselines in the report, the four named PNGs opened in round 5
- Owner OK on the four baselines before `make end-task` — pending: the owner's words for this rework
- `make check` then `make check-task` green — pending: check-task after the stamp at 26a9106d
### Observations
- Stale doc comments: `LoadFocusBars.tsx:34` says rows stack "narrower than 18rem" (now 12rem), `LoadFocusBars.tsx:64`
  says "a 3-column grid from `lg`" (now stacked rows in the right column of a two-column card).
- `WellnessView.tsx:298` (from M6.121, 32f4a7b): the `load` arm of the caption ternary is redundant with line 304.
- Round 5 observations on the select rule and the Last 7 days band still hold.
### Not reviewed
none
