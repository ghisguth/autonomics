# M4.24 — falsifier

## Round 1 — 6d40e38c (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In worktrees/falsify-M4.24 I made 16 one-line mutations and ran the wellness and TimeSeriesChart
vitest files (127 tests) after each. I expected every spec'd number to turn a test red. Red: row-index window
instead of calendar days, HEADROOM 1, earliest day instead of latest, partial rows drawn, no all-empty fallback,
Hydration zero filter weakened to null only, empty-title order reversed. Still green: trailing window of 4, 8 or 16
days instead of 7; load scale without the target max; median of an even count taking the upper middle value; strict
inside-target test; note drawn on an empty chart; odd span on the last chart, not the last narrow one.
### Findings
1. The 7-day window length is not pinned. `addDays(date, 1 - 4)`, `0 - 7` and `1 - 16` in `trailingMean` all
   pass, because the test's readings (Nov 1-4, then Nov 20) fit any window from 4 to 16 days. Smallest fix: add a
   reading 7 days before a mean day, so it falls just outside the window and changes the mean (e.g. Nov 1-4 and
   Nov 8 -> Nov 8 has 4 readings in Nov 2-8, and a wrong window gives another value or null).
2. Nothing pins the load scale `1.1 × max(value, target max)` (Done-when 10). Changing `[row.value, row.max]` to
   `[row.value]` passes, because in the fixture a value (700) is larger than every target max (650). Smallest fix:
   add a case where a target max is the largest number (e.g. Aerobic high 600 with target max 650, scale 715).
3. The basal median is only tested on an odd count (1700, 1712, 1900). Replacing
   `(values[middle - 1] + values[middle]) / 2` with `values[middle]` passes. Smallest fix: add a case with an even count
   (e.g. 1700, 1710, 1720, 1900 -> `Basal median 1,715 kcal`).
### Done-when
- (1) grid `lg:grid-cols-2`, HRV `wide`, odd last narrow spans, Vo2Section outside: met (WellnessView.tsx; tests
  red on the undo per the claim; baselines show two columns).
- (2) ACWR band 0.8-1.5 Optimal good: met (wellnessFamilies.ts; test).
- (3) short-sleep line from `settingsQuery` with `enabled` only on sleep, number guard, `references(context)`: met.
- (4) bars for Max HR, Sweat loss, Heat, Altitude, no stack: met.
- (5) hidden empty charts with one muted line in chart order, fallback when all empty, `hideWhenZero` on Hydration:
  met (the fallback, order and zero mutations went red).
- (6) Energy Active only plus `note`; Steps `stepsMean7` from `trailingMean: 7`, source `steps`, so
  `metricsOf` is unchanged; Drained `--chart-3`: met in code. The window length and the median are not proven
  (findings 1, 3).
- (7) short headers and units on every column and the phase table, `value` passed: met (diff checked against the
  brief list, including `Batt −` with U+2212).
- (8) `phaseTone` exported from phaseBands.ts, cell classes good/bad/muted, text kept: met.
- (9) acclimation `zeroIsEmpty`: met.
- (10) LoadFocusBars: met in code, and the mobile baseline shows the rows wrapping below the caption. The scale
  is not proven (finding 2).
- tests red at BASE: claimed 24. Not re-run at BASE; the mutations above stand in for that.
- baselines: 16 PNGs in their own commit 6d40e38, exactly the brief's 4 + 12; none in c9542d6; `empty-wellness-*`
  and other pages unchanged. I opened load desktop and mobile and activity desktop and found nothing unexplained.
  The report's `## Visual baselines` list does not exist yet and must name all 16.
- phone 375 px: wellness-load-mobile-light shows the bars wrapping and no sideways page scroll.
### Observations
- `lastNarrow` vs the plain last index cannot be told apart today, because the only wide chart (HRV) comes first.
  A wide chart in the middle would leave a hole. That is fine for now.
- The fill counts as inside the target with inclusive bounds. No test pins the boundary, and the brief does not
  say which it should be.
- With the Load family and no `loadBalanceFeedback` on any day, an empty flex `div` is still rendered (one extra
  gap-6). This is cosmetic.
- The `note` is hidden on an empty chart. No test covers it, and the brief does not ask for it.
### Not reviewed
I did not open the recovery, sleep, vitals or acclimation PNGs or the dark baselines. I did not re-run the
WellnessPage tests at BASE.

## Round 2 — 8f6ee17b (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** On 8f6ee17b I re-ran the round 1 mutations (130 tests). Red now: a window of 8 or 16 days, a scale
without the target max, the upper middle value as median. Still green: a window of 4 or 6 days instead of 7.
### Findings
1. Finding 1 of round 1 is half fixed. The new test (Nov 1, 2, 3, 8, dash on Nov 8) bounds the window from above.
   The old test only needs 4 days (Nov 1-4), so `addDays(date, 1 - 4)` and `1 - 6` still pass. The 7 is not pinned.
   Smallest fix: a mean day whose 4th reading is exactly 6 days earlier, e.g. readings Nov 2, 3, 4 and 8 -> Nov 8
   shows the mean of the four (a 6-day window gives a dash).
### Done-when
- Same as round 1. The scale (10) and the median (6) are now proven. The window length (6) is still proven only
  from above.
### Observations
none new
### Not reviewed
I did not run the windows of 5 or 7 days. The 5-day window falls under the same reasoning as 4 and 6, and 7 is
the code itself.

## Round 3 — 67b6572c (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** On 67b6572c I set the steps window to 4, 5, 6 and 8 days and MIN_MEAN_READINGS to 3, and ran the
wellness and TimeSeriesChart vitest files after each. I expected each to go red, and each did: 4, 5 and 6 fail
"starts the steps window 6 days back", 8 fails "ends the steps window after 7 calendar days", and the minimum of 3
fails two tests. Unmutated, all 131 pass. The scale and median mutations were red already in round 2, and the new
commit only adds a test.
### Findings
none
### Done-when
- (6) The trailing window is now pinned at exactly 7 calendar days, and the minimum at 4 readings. The other items
  are as in rounds 1 and 2: met.
- The report still has to list all 16 baseline PNGs under `## Visual baselines`.
### Observations
As in round 1, non-blocking.
### Not reviewed
none new
