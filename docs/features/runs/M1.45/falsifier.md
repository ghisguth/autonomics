# M1.45 — falsifier

## Round 1 — 39620bd8 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I did four mutations in `worktrees/falsify-M1.45`, plus one throwaway vitest. (1) I added
`e.Date >= firstDay` to the history query in `WellnessStore.GetBodyAsync`, which cold-starts the trend. I expected
`GetBodyShouldCarryTheWeightTrendFromReadingsBeforeTheRangeAsync` to go red, and it did: `[82.0, null, null]` instead
of `[81.0, null, null]`. (2) I rounded the running value to 2 decimals at every step of `WeightTrend.Calculate`, and
only `CalculateShouldRoundOnlyTheOutputOfALongHistory` went red. (3) I swapped `Rounding.Round` for banker's
`Math.Round` and same-instant `Average` for `Last()`. The rounding test and the averaging test went red, one each.
(4) In the throwaway vitest I gave a `connect` trend series without `dots` two values on one day between other days,
which is the user's own case of 10 scale readings on 9 days. I expected 0 dots and got 2.
### Findings
1. The trend line grows dots on any day with two scale readings, though §3 of the design says the Trend line has no
   dots. `seriesDot` still applies the `sameDay(index ± 1)` rule to `connect` series, so both same-day trend points get
   a circle. The implementer's own `/tmp/autonomics/M1.45-screens/scale-1280-light.png` shows a stray purple dot on
   the Trend line at the day with two readings. Command: a vitest that renders `TimeSeriesChart` with series
   `{ key: "t", kind: "line", connect: true }` and data on `2026-10-07`, `2026-10-24` (twice) and `2026-10-29`. It
   expects `.recharts-line-dots circle` to have length 0 and gets 2. Smallest fix: in `seriesDot`, skip the same-day
   rule for a `connect` line, so its dot depends only on whether another day has a value. Add a `TimeSeriesChart`
   test with two same-day values on a connected line without dots, asserting 0 circles.
### Done-when
- WeightTrendTests: met. I ran
  `dotnet test --project src/Autonomics.Analytics.Tests --filter-class "*WeightTrendTests"`: 11 passed.
  Mutations (2) and (3) each turned exactly the matching test red.
- BodyReadComponentTests: met. The new test plus the 26-column exclusion pass. Run with ExportComponentTests:
  20/20 passed. The cold-start mutation (1) turns it red.
- WireContractTests and wireContract.test.ts: met. C# 3/3 passed, and the vitest run is below.
- The vitest items: met. `npx vitest run src/body src/components/charts src/api` gave 12 files, 201 tests passed. I
  read every assertion the brief lists (one `M` path, dot count, stroke-width 1, the stack top, height 160, fatMassKg,
  changeOver null cases, the Trend column, one Mass row per day, `lg:grid-cols-3`, no tone, ten tape charts).
- Hex grep over the changed ts/tsx files: met, no output (exit 1). I did not re-run `npm run build`; it was claimed.
- Screenshots: met. The files are under `/tmp/autonomics/M1.45-screens/`, including mass at 30/90/365 d and
  375/1280 px. The 375 px `scrollWidth` is 391, not 375. The implementer traced it to the footer status row and
  reproduced it on the untouched Wellness page, so it is accepted as pre-existing.
- `make check-task`: not run yet. It comes after the stamp, by the implementer.
### Observations
- The amendment's bar-width floor was "6 px, capped by the reading spacing". There is no cap, so at 365 d and 375 px
  the bars overlap into an almost solid area (`mass-365d-375.png`). It still reads, but the bars no longer separate
  readings. It also means a later day's fat-free rect can cover the top of an earlier day's fat rect.
- `seriesDot` for a `connect` series scans all rows for each dot, which is O(n²). That is harmless at Body's volumes.
- `BodyPage.test.tsx` is outside the Touch list. The one-word change ("Torso" -> "Neck") is forced by removing the
  chart and is fine.
- `BodyChange.latestDate` is computed but never rendered.
### Not reviewed
I did not run the rest of the full vitest suite, `npm run build` or a live dev-server check. DST is covered only by
reading the code: `dt` uses naive `TotalDays`, as documented.

## Round 2 — a25a2aa5 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I did two things in `worktrees/falsify-M1.45`. (1) At a25a2aa5 I re-ran the round 1 repro: a
connected trend without dots, with two values on one day between other days. I expected 0 dots and got 0. In the same
throwaway file, a connected line whose only day has two readings still drew 2 dots. A plain, non-connect line still
drew its same-day dots, so the M1.44 rule is unchanged. All of `src/components/charts` passed: 92 tests. (2) I put the
39620bd8 `TimeSeriesChart.tsx` back under the new test. I expected the new test to go red, and only it did: "draws no
dot on a connected line for two readings of one day between other days" failed, 1 failed and 50 passed.
### Findings
none
### Done-when
- Round 1 finding 1: fixed. The fix commit has a red-to-green test, shown by experiment (2).
- The other Done-when items are unchanged since round 1, where they were met. The fix touches only `seriesDot` and
  its test. `make check-task` is still to be run by the implementer after the stamp.
### Observations
The round 1 observations stand: no cap on the 6 px bar width at 365 d, the O(n²) `seriesDot` scan, and the unused
`latestDate`.
### Not reviewed
I did not re-run the full vitest suite or `make check`; both were claimed green at a25a2aa5.
