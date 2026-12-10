# M1.26 — falsifier

## Round 1 — 19ee1d4 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree I set `offset: 10` back to the default `offset: 5` in `TimeSeriesChart.tsx`.
I expected the new label test to go red. It failed with `expected -1 to be greater than or equal to 0`, and the
other 30 tests stayed green. With the fix restored, all 31 pass. I also re-measured the deployed local page with
Playwright on every TimeSeriesChart: wellness at 320/375/768/1280 px, body and summary at 375/1280 px. In every case
the rotated label's left edge is 2.26 px inside the SVG (35.26 vs 33; 99.26 vs 97 at 1280 px). The VO2 ticks are
50, 50.75, 51.5, 52.25, 53, so the domain is [50, 53].

### Findings
none.

### Done-when
- yDomain.test.ts local-figures case (50.2..52.2 + rolling mean -> [50, 53]): met. It is in the diff and passes in
  `npx vitest run src/components/charts` (31 passed). It is marked passes-at-base, which is right: the brief diagnosed
  the domain as already adaptive.
- TimeSeriesChart.test.tsx assertion that fails at Base: met. The mutation above turns it red.
- Before/after observation: met by my re-measurement of the deployed page, which matches the claimed after-figures at
  375 and 1280 px. The screenshot at 375 px shows the VO2 axis at 50..53 and "ml/kg/min" fully visible. Make sure the
  report quotes both widths.
- `make check` then `make check-task`: make check is the implementer's claim (not re-run); check-task comes after
  this round.

### Observations
- The test models the rotated box as x +/- 6 px. In Chromium the real box starts 7.74 px left of the label's x.
  So offset 6 or 7 would pass the test and still crop by up to 1.7 px. The test is weaker than the browser, but
  offset 10 clears it.
- Moving the label 5 px right leaves a 0.26 px gap between its right edge (50.26) and the widest VO2 tick "52.25"
  (left 50.52) on wellness. `axisWidth` sizes the axis from the domain ends "50"/"53", not from the fractional ticks
  recharts draws. Nothing overlaps today, but it is tight. The body and summary charts have 17+ px of room.
- Scope: the diff touches only `components/charts/` (3 files), as the brief allows.

### Not reviewed
`make check` was not re-run by me.
