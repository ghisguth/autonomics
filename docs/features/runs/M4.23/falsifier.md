# M4.23 — falsifier

## Round 1 — c69c739d (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I applied 15 one-line mutants in worktrees/falsify-M4.23 (script
/tmp/autonomics/Autonomics/falsify-M4.23/mut.sh) and ran the dashboard, Sparkline, DashboardPage and fixtures tests
after each; I expected every Done-when behaviour to go red; 6 went red (window end `<` instead of `<=`, phase by the
VO2 day instead of the trend end, empty state forced off, Today label forced on, feedback taken from the load day,
TrainingSnapshot moved above ThrottleCard), but the two mutants that swap the range end `to` for `today` stayed
green, and no visual shot can catch them because the frozen visual clock has `to` equal to today.

### Findings
1. The activities of `to` (Done-when tile 4) are not pinned against `today`. Mutant in TrainingSnapshotView.tsx:
   the `activitiesOn(..., range.to)` call takes `today` instead. All 59 tests stay green. The only test with
   `today` not equal to `to` ("names the day instead of Today") never asserts the list; under the mutant it shows
   "Nothing logged" instead of "Threshold · 8.4 km" unnoticed.
   ```bash
   perl -0pi -e 's/strength\.data : undefined, range\.to\)/strength.data : undefined, today)/' \
     src/dashboard/TrainingSnapshotView.tsx
   npx vitest run src/dashboard
   ```
   Smallest fix: in that test, assert the list items are `["Threshold · 8.4 km"]` under "Thu, Nov 12".
2. The VO2 "as of" line (Done-when tile 1: shown when the day is not `to`) is not pinned against `today`. Mutant:
   `vo2.date === range.to` becomes `vo2.date === today`; all tests stay green, because every VO2 assertion runs with
   `today` equal to `to`. Smallest fix: one assertion with `today` after `to` and the latest VO2 on `to` (no
   "as of"), next to the existing as-of case.

### Done-when
- Section h2 below the strip, grid 1/2/4, bordered `bg-surface` tiles with h3, links `min-h-11` carrying the range —
  met: TrainingSnapshotView.test.tsx and DashboardPage.test.tsx (order mutant went red), shots show it.
- Windows anchored at `to`; wellness `to-89..to` under `dashboard` with the 17 `SNAPSHOT_METRICS`; runs and
  strength from the earlier of `from` and `to-6` — met: TrainingSnapshot.test.tsx URLs for 30d and a 2-day range;
  window-end mutant red.
- Tile 1 VO2 max (value, as of, phase chip, rollingMean sparkline over bands, link) — met in code and shots; the
  as-of test gap is Finding 2.
- Tile 2 Load focus (feedback, three bars, per-bar 1.15 scale, inside/outside/neutral, dashed outline, link) — met;
  own LoadRow instead of LoadFocusBars is justified (different scale and no-target mode).
- Tile 3 Acute:chronic (`343 / 385`, ACWR 2 decimals, chip tone from status, 28-day sparkline over the optimal
  band) — met; the HIGH status test pins the tone to Garmin's status.
- Tile 4 Last 7 days (formatDayRange, counts, km, sets with null skipped and the titled dash, Today/day label,
  activities of `to`, two links) — met in code; the list's anchor is Finding 1.
- Loading, error (`role="alert"`) and empty states per tile; failed runs read keeps strength — met: view and
  container tests.
- Sparkline plain SVG, `aria-hidden`, `preserveAspectRatio="none"`, non-scaling stroke, `h-10`, day-index gaps,
  domain over ranges, bands clipped, pure geometry — met: Sparkline.test.tsx (8).
- Fixture route `range` plus `SNAPSHOT_METRICS` with the comment — met; valid because `defaultRange` is
  `presetRange(90, …)`, from = to-89; fixtures and App tests: 42 passed.
- Vitest lists — met (59 targeted tests green at c69c739d).
- Baselines — accept in its own commit 24d3bd5 (PNG only). 18 PNGs: I opened the dashboard desktop light (old and
  new), api-error mobile dark and garmin-login mobile light (old and new): only the snapshot section is new; the
  login shots change because the dashboard behind the dialog grew. The report's `## Visual baselines` list is not
  written yet: check it at `make end-task`.
- 375 px check — met by the mobile shots I opened: no wrapped tile text, no sideways overflow.

### Observations
- Survivors covered only by `make visual` (acceptable proof, noted): fill width fixed at 50%, target outline at
  left 0, acute sparkline over 90 days instead of 28, VO2 sparkline from `vo2Max` instead of `rollingMean`, range
  fill token neutral instead of positive.
- `loadFocus` picks the load day on any of the three loads, but no test has a day with only Aerobic high or
  Anaerobic (mutant "Aerobic low only" survives).
- The container passes `todayIn(new Date())`; a mutant passing `range.to` survives (no container test asserts the
  Today label with `to` in the past). Covered in the view, so informational.
- New file src/shell/DashboardPage.test.tsx sits outside the brief's Scope list (the brief put the order check in
  TrainingSnapshotView.test.tsx); visual/scenarios.spec.ts edit is a justified deviation.

### Not reviewed
- The remaining 14 baseline PNGs beyond the four opened; `make visual` and the full vitest suite were not re-run
  (claimed by the implementer, run by `make check-task`).

## Round 2 — d70a7591 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At d70a7591 in worktrees/falsify-M4.23 (script /tmp/autonomics/Autonomics/falsify-M4.23/mut2.sh) I
re-applied both round-1 survivors and ran the 59 targeted tests after each; I expected each to go red now. Making
`activitiesOn` use `today` turned "names the day instead of Today…" red, and making the as-of check use `today`
turned "does not say as of when the latest value is on the range end" red: 1 failed, 58 passed each time. The
unmutated tree is green (59 passed), and the empty-state mutant still goes red.

### Findings
none

### Done-when
- Tile 1 "as of" relative to `to`: met, now pinned by a test where `today` is 2026-11-18 and `to` is 2026-11-12.
- Tile 4 activities of `to`: met, now pinned by the list assertion `["Threshold · 8.4 km"]` under "Thu, Nov 12".
- All other items: unchanged since round 1 (the new commit only touches TrainingSnapshotView.test.tsx), still met.

### Observations
- The test title "…and says when nothing was logged" is stale: the test now expects a logged run, and nothing in
  it asserts "Nothing logged". This is a wording nit only.
- The round-1 observations still apply: some changes are caught only by `make visual`, the `loadFocus` single-load
  day is untested, and so is the container's `today`.

### Not reviewed
- The other 14 baseline PNGs (unchanged since round 1); I did not run `make visual` or the full vitest suite.
