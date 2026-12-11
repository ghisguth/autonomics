# M4.20 — falsifier

## Round 1 — abc69738 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M4.20` I made 32 single-line mutations and ran the matching vitest file after
each one. 28 went red as expected: sparse `<` to `<=`; legend `>= 2` to `>= 1`; dropping `ranges.length` from the
legend count; not skipping partial points in the header; taking the first reading instead of the latest; leading
with a dashed series; the average using the unit's decimals; removing the line `activeDot`; leaving references out
of the y domain; bare `allowDecimals`; removing the y `tickFormatter`; `formatDecimal` or `String` in `axisWidth`;
the header label at `>= 1`; header values not grouped; the sr-only reference list removed; DailyTable's
`index > 0`, the `value !== undefined` guard and `every` to `some`; no `onScroll`; no resize listener; the footnote
removed; the unit drawn inline; `pointer-events-none` removed. Four survived, none a defect: the header label at
`>= 3` (no unit test, but the VO2 baseline header "Measured 51.1 ml/kg/min" pins it in `make visual`); `toFixed(1)`
for k ticks (the same text for the tested values); `EDGE_SLACK` (a tolerance); and the Decision 3 decimals for mmHg,
brpm and unknown units (no unit test; see Observations). I also rendered edge cases for tick and header text (bar
plus reference, small bar tops, a `min` bar under 2, a flat %, a ratio, a negative bpm, an empty unit). None printed
two equal ticks, and every tick used the unit's decimals.
### Findings
none blocking
### Done-when
- (1) Header latest · avg, grouped, label with 2+ series, partial skipped, empty keeps its title, no y label —
  met: the `TimeSeriesChart header` tests pass and their mutants go red. In the baselines the header reads
  `162 load · avg 192.9` and the rotated label is gone.
- (2) Legend only with 2 or more entries — met: the mutants `>=1` and no-ranges go red. The baselines show a legend
  for series plus range.
- (3) No beads on a dense line, dots on a sparse one, `activeDot` r 3 — met: the tests and mutants are red/green.
  Acute load in `wellness-load-mobile-light` has lost its beads, and VO2 Measured keeps its dots.
- (4) Decimals per unit, whole ticks at 0 decimals, k ticks including bars, `axisWidth` on formatted labels — met
  for the units tested (kg, bpm, ratio, steps). My probe shows `12k`/`15.1k` on a bar axis.
- (5) Band tokens 12%/16% `color-mix`, both themes, mapped, used by `bandFill` — met: the `tokens.test.ts` band
  block exists. The dark baseline shows the VO2 phases as translucent.
- (6) `references` prop: band and line, extends the domain, not in the legend, sr-only list, unused by families —
  met: tests and mutants. `git diff --stat` shows no family or view file.
- (7) DailyTable `unit` line, `value` hiding with footnote (never the first or an unvalued column), right-edge fade on
  scroll and resize — met: tests and mutants. The mobile baselines show the fade.
- Vitest red/green — met: the charts, DailyTable and tokens suites pass (136 in `src/components`). Old tests were
  updated as the claim says.
- Visual accept in its own commit — met: abc6973 holds only the 26 PNGs. They are all body-*, summary-* or
  wellness-*, with no empty-*, dashboard, runs, strength or settings. I compared old and new for
  `wellness-load-mobile-light` and `wellness-mobile-dark`: they show only the intended changes. The report's
  `## Visual baselines` section does not exist yet (`make end-task` enforces it).
- `make check` / `make check-task` — not mine to run. `make check` was claimed green.
### Observations
- No unit test pins the Decision 3 decimals (score, points, mmHg, min, kcal, ml, ms, km, cm, h, brpm, ml/kg/min,
  unknown). A `units.test.ts` table test would be cheap. Today only the visual baselines guard some of them.
- The test "names the lead series when there are two or more" uses three series. The common two-series case is
  pinned only by the visual baselines.
- The test name "14.5k is narrower than its five digits" is inaccurate: `14.5k` and `14500` are both 5 characters,
  and the test passes with unformatted labels on the bar path.
- k ticks are applied per tick, so one bar axis mixes scales: `0, 4000, 8000, 12k, 16k`. This follows the brief
  literally.
- A bar axis with a reference has a fixed domain, so recharts ends it on an uneven tick, for example
  `0, 25, 50, 75, 90`. No family uses it yet.
- An empty `unit` would print a double space in the header. No family has one.
### Not reviewed
I compared only 2 of the 26 baselines image by image; the other 24 I matched by name to the expected families. I did
not check the tooltip, which is unchanged and recorded as Found-not-fixed.
