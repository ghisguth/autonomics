# M1.24 — falsifier

## Round 1 — 6b18ae8 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In the falsify worktree I made seven mutations, one at a time, and ran the chart and WellnessView
suites after each. Two went red as expected: isolated-dot `&&` changed to `||` (red: dot test) and the bar rule
`some` changed to `every` (red: the mixed bar+line case). Five survived: yDomain reading only the first series
(`series.slice(0, 1)`), `labelWidth = 20` changed to `0`, dropping the `+1` char for an `"auto"` top,
removing `clean()`,
and `legendType="circle"` changed to `"square"`. I also rendered probe charts to read the real ticks and widths. The
widths are wide enough in every case I tried (HR 58 px for `43|46|49|52|53`, ACWR 51 px for `0.7..1.4`, Steps 88 px
for `16000`, negative 81 px for `-1546`).
### Findings
1. The brief's Known trap ("a domain that ignores the second series … clips the line") has no test. In the VO2
   fixture in `yDomain.test.ts`, the rolling mean (50.1..51.5) lies inside the measured range (49.6..52.8), so a
   yDomain that reads only the first series still returns `[49, 53]`. To show it: mutate `series.map` to
   `series.slice(0, 1).map` in `yDomain.ts`, then `npx vitest run src/components/charts` → 34 passed. Smallest fix:
   add a case where the line series goes past the point series (for example mean 54), expecting a domain that covers it.
2. The test does not hold the rotated label's room in the axis width, which is the cropping the user reported. In
   the "widens the y axis for five-digit ticks" test, `>= 20 + 5 * 7` is already met by the tick text alone. Setting
   `labelWidth = 0` (or dropping the `"auto"` +1) leaves it green: `npx vitest run src/components/charts` → 34 passed.
   Smallest fix: assert the width exactly for a known domain (for example `[43, 53]` → 58, Steps 14500 → 88), or
   assert width minus label room >= tick chars × char width.
### Done-when
- TimeSeriesChart unit-once test and yDomain example tests — met. All five brief examples are pinned. The unit-once
  test checks `.recharts-label` has length 1 and that no tick contains `km`. The implementer says these were red at
  BASE; I did not re-run that, but the label-to-unit hunk-undo covers it.
- Point series renders dots and no line stroke, and WellnessView passes VO2 Measured as point — met. The dots are
  2 circles with r=3 and fill `var(--chart-2)`. The curve has stroke-width 0 and stroke-opacity 0. In WellnessView,
  Measured is 0 and Rolling mean is 2.
- Line values on days 1, 3 and 4 draw a dot on day 1 only — met (1 circle; red under the `||` mutation).
- BodyPage `?family=nope` shows Scale — met (passes, marked passes-at-base as the brief expects).
- Eye check on the local deployment (dark/light, desktop/375 px; VO2, Training load, Steps, one Body chart) — NOT
  met. The implementer says it was not done and no deployment was run. jsdom has no layout, so tests cannot show
  that the rotated label does not overlap or clip the ticks.
- `make check`, then `make check-task` — make check is the implementer's claim. My run of `npx vitest run src`
  passed 41 files and 353 tests, and `npx tsc -b --noEmit` exited 0. check-task is still to come.
### Observations
- The ticks on a fixed fitted domain are Recharts' even split from `lo`, not nice numbers. HR gives
  `43|46|49|52|53` (crowded last step) and `[-1234, 5000]` gives `-1546|454|2454|4454|5312`. This follows the brief's
  domain rule and is not a defect against it, but look at it during the eye check.
- `clean()` in `yDomain.ts` is not needed for any pinned example (it survives removal). Its comment says why it is
  there, but no test shows the case.
- The point series' circle legend icon is not pinned by any test.
- Scope matches the brief. The `docs/features/briefs/M2.3.md` and `M2.5.md` changes in `git diff b750c301` come from
  other tasks' brief commits.
### Not reviewed
Rendering in a real browser (layout, the label next to five-digit ticks at 375 px, theme contrast).

## Round 2 — 87363b0 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** NO-GO
**Experiment:** I checked out 87363b0 in the falsify worktree. `git diff --stat 6b18ae8..HEAD -- src/` shows only
`TimeSeriesChart.test.tsx` and `yDomain.test.ts` changed, so production code is the same as in round 1. I re-applied
the five round-1 mutations that had survived, plus two new ones, one at a time, and ran the chart and WellnessView
suites after each. Every one is now red:
- yDomain reading only the first series (`series.slice(0, 1)`): red, "takes every series into account".
- yDomain reading only the last series (`series.slice(-1)`): 2 red.
- `labelWidth = 0`: red, "reserves 20 px…" and "widens the y axis…".
- Dropping the `"auto"` +1 character: red, "widens the y axis…".
- `legendType="square"`: red, "uses a circle legend icon…".
- `tickCharWidth` 7.5 changed to 7: 2 red.
- The round-1 kills still hold: isolated-dot `||` is red and bar rule `every` is red.

At 87363b0 the full `npx vitest run src` passed 41 files and 356 tests.
### Findings
1. The eye-check Done-when item is still not measured. The implementer says the local deployment serves the old
   build and was not redeployed. That item is the only proof that the rotated label sits beside the ticks without
   overlap or clipping at 375 px in both themes. jsdom has no layout, and the width tests only pin the arithmetic.
   I require it: deploy, or run `make dev-server` (cheap and not shared), look at the VO2, Training load, Steps and one
   Body chart in dark and light theme at desktop width and 375 px, and name what was seen in the report.
### Done-when
- Unit-once test and the yDomain examples, now including the multi-series case — met.
- Point series dots and no line stroke, WellnessView VO2 point — met. The circle legend is now pinned as well.
- Isolated dot on day 1 only — met.
- BodyPage `?family=nope` shows Scale — met.
- Eye check on the local deployment — NOT met (Finding 1).
- `make check` / `make check-task` — the implementer runs these after GO. My vitest run is green.
### Observations
Round 1's tick-spacing observation still applies (`43|46|49|52|53`): look at it during the eye check.
### Not reviewed
Real-browser layout. It is the open Done-when item.

## Round 3 — cfa1c0d (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I set `labelWidth = 0` again at cfa1c0d in the falsify worktree and ran
`npx vitest run src/components/charts`: 2 tests failed, as expected. After reverting, the full
`npx vitest run src` passed all 356 tests. Since 6b18ae8 only the two test files under `src/` changed
(`git diff --stat 6b18ae8..HEAD -- src/`). `git ls-files --others` under `src` is empty, so no harness file was left
behind. `git status` shows only the untracked run dir.
### Findings
none
### Done-when
- Tests (unit-once, yDomain examples including the multi-series case, point dots, VO2 as point, isolated dot,
  BodyPage fallback) — met in rounds 1 and 2. Every mutation still fails a test.
- Eye check — met by the implementer's report. The real `TimeSeriesChart` was rendered under `make dev-server` with
  synthetic data, in light and dark, at 1100 px and in a 375 px window. The report lists the VO2 chart (49-53, the
  unit once and uncropped, dots and a line), Training load (bars from 0), Steps (16000 ticks beside the rotated
  label, nothing clipped) and a kg line chart. I accept it, because every chart in the brief's list is this one
  component and the y-axis side was fully visible at 375 px.
- `make check` / `make check-task` — the implementer runs these after this GO.
### Observations
- The eye check used a temporary harness page, not the real `/wellness` and `/body` routes or the deployment. The
  "Body chart" was a kg line chart standing in for one. Headless Chrome cut off the right edge at 375 px. The report
  should say this plainly.
- Fitted ticks are evenly split, not round numbers. The legend circle icon is larger than the plotted dot (r=3).
  Both are cosmetic and could be a backlog row.
### Not reviewed
The real pages on a redeployed build.
