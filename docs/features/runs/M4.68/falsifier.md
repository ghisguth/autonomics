# M4.68 — falsifier

## Round 1 — b6b7b10b (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated every line the diff adds in a scratch worktree — headline filter and its boundary, muted
opacity, decimals, both window bounds, the reading count, the `< 4` threshold, the stale-front shift, the call-site
args, the forwarding and the spec wiring — and ran the one target test each time; I expected every mutation to go
red. Twenty went red on exactly the tests that pin them. The one survivor: `if (value !== null)` → `!== undefined` in
`trailingMaxes` (null days counted as readings) passed all 58 wellness tests, and a probe fixture (one null day
inside a 3-reading window) is green on the real code and red on the mutant (`'170'` where the brief says `—`), so
the suite simply has no null day inside a peak window.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | deleted the `(headlineBefore === undefined \|\| point.date < headlineBefore)` term from `headerText`'s filter (`TimeSeriesChart.tsx:228`) | Done-when 4 | caught: 2 red (exclusion test, no-complete-day test) |
| E2 | same filter, `<` → `<=`, drops the last complete day too (`TimeSeriesChart.tsx:228`) | Done-when 4 | caught: 2 red — the boundary is pinned |
| E3 | `fillOpacity={s.muted === true ? partialOpacity : undefined}` → `{undefined}` (`TimeSeriesChart.tsx:199`) | Done-when 1 | caught: muted-dots test red |
| E4 | dropped `headlineAvgDecimals ??` (`TimeSeriesChart.tsx:238`) | Done-when 4 | caught: decimals test red; the `??`-null side stays pinned by the same test's floored render (`44.3`) |
| E5 | `trailingMaxes` window `addDays(day.date, 1 - window)` → `2 - window` (8-day window) | Done-when 2 | caught: day-8 cutoff test red; both-ends-in stays pinned (Nov 7 = 300 from the `from` day itself) |
| E6 | `const count = next - left` → `deque.length` (`WellnessView.tsx:152`) | Done-when 2, Amendment 2 | caught: 4 red incl. the rising-week test |
| E7 | `count < MIN_MEAN_READINGS` → `count < 3` (`WellnessView.tsx:153`) | Done-when 2 | caught: 4 red incl. the `< 4` null test |
| E8 | deleted `headlineBefore={today !== undefined && chart.completeDaysOnly === true ? today : undefined}` (`WellnessView.tsx:323`) | Done-when 4 | caught: 2 red (WellnessView today-headline, WellnessPage forwarding) |
| E9 | `metricsOf` `s.source` → `s.key`, would leak `maxHrPeak7` into `metrics=` | Done-when 3 | caught: vitals spec test red |
| E10 | vitals spec: `mutedPoint(` → `point(` and peak window `7` → `8` (`wellnessFamilies.ts:253`) | Done-when 3 | caught: 2 red (spec test, day-8 cutoff) |
| E11 | `make visual ONLY=wellness-vitals` in the scratch worktree | gate: pages.spec wellness-vitals | caught: 2 passed, 2 skipped (families light-only); both shots re-render and differ from BASE exactly in the Max HR card, table columns identical |
| E12 | deque pop `<=` → `<` (`WellnessView.tsx:136`) | fix: WellnessView.tsx:136 | equivalent: tie handling only — the front index may change, `values[deque[0]]` (the max) cannot |
| E13 | `if (value !== null)` → `if (value !== undefined)` in `trailingMaxes` (`WellnessView.tsx:123`): null days counted as readings | Done-when 2 | escaped: 58 green — no vitals test puts a null day inside a peak window; the steps *mean* multi-year test pins its null skip (`WellnessView.test.tsx:320`), the peak has no counterpart |
| E14 | `maxOf` cache recomputed every call instead of `if (byDate === undefined)` (`WellnessView.tsx:63-65`) | fix: WellnessView.tsx:63 | equivalent: pure memoisation of a pure function, same key → same value |
| E15 | type-only hunks (`types.ts:18`, `TimeSeriesChart.tsx:39`, `TimeSeriesChart.tsx:41`, `WellnessView` props, `WellnessPage.tsx:42`) | Done-when 1 | equivalent: no runtime; the `spa-types` gate and the page test (fake timers → real `useToday`) pin them |
| E16 | dropped the `chart.completeDaysOnly === true` gate (`WellnessView.tsx:323`) | Done-when 4 | caught: the no-`completeDaysOnly` chart keeps its full headline test red |
| E17 | `chartPoints` ternary: `trailingMax` branch → `numberOf(day, s.source, s.divisor)` (`WellnessView.tsx:37`) | Done-when 2 | caught: 4 red (peak window, day-8, rising week, multi-year); the `trailingMean` branch stays pinned by the existing mean tests |
| E18 | dropped both new args at the call site, `headerText(data, series, unit)` (`TimeSeriesChart.tsx:308`) | Done-when 4 | caught: 3 red (exclusion, no-complete-day, decimals) |
| E19 | upper bound `dates[next] <= day.date` → `<`, a day's own reading never enters its window (`WellnessView.tsx:135`) | Done-when 2 | caught: 4 red |
| E20 | lower bound `dates[left] < from` → `<=`, the window's first day drops out (`WellnessView.tsx:144`) | Done-when 2 | caught: day-8 test red (Nov 7 loses its 300) |
| E21 | `if (deque[0] === left)` → `if (false)`, a stale max is never shifted out (`WellnessView.tsx:145`) | Done-when 2 | caught: day-8 red with the stale `'300'` still read on Nov 8 |
| E22 | `s.trailingMax ?? 1` → `?? 2` (`WellnessView.tsx:118`) | fix: WellnessView.tsx:118 | equivalent: the caller's ternary (`WellnessView.tsx:37`) only calls `trailingMaxes` when `trailingMax` is set, so the fallback is unreachable |
| E23 | `seriesDot` JSX reformat attributes `key` (`TimeSeriesChart.tsx:193`), `fill` (`TimeSeriesChart.tsx:198`), `stroke` (`TimeSeriesChart.tsx:200`) | fix: TimeSeriesChart.tsx:193 | equivalent: same `key`/`fill`/`stroke` as before the reformat; the only new behaviour is `fillOpacity` (E3) |
| E24 | probe fixture: `{ ...emptyDay("2026-11-04") }` inside the first peak test's window, under the E13 mutant (`WellnessView.tsx:123`) | Done-when 2 | caught: red on the mutant (`expected ['Wed, Nov 4','—','170'] to deeply equal ['Wed, Nov 4','—','—']`), green on the real code — the one-line fixture pins the skip |

### Findings
1. The "skipping `null` days" clause of the 7-day peak has no test: a window of 3 readings plus a null day must be
  `null`, but no vitals test puts a null day inside a window, so counting nulls as readings survives the whole suite —
  E13 escaped (58 passed), and E24 shows the defect is observable and the fix one line: add
  `{ ...emptyDay("2026-11-04") }` inside the first peak test's window and expect `"—"` in row 4 (green on the real
  code, red on the mutant).

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/wellness-vitals-desktop-light.png | Max HR card: BASE is full-opacity scattered dots, one-entry legend, `98 bpm · avg 135.8` (today included); new shot is faint daily dots + green 7-day peak line, two legend swatches (line-dot and dot), `Max HR 174 bpm · avg 136` — 174 is Nov 17, today's 98 excluded yet its dot still drawn at the right edge; table Max HR column identical to BASE | right: label sits beside the value, whole-bpm avg, muted dots visibly fainter, other four cards unchanged |
| pages.spec.ts/wellness-vitals-mobile-light.png | same card on the phone column: BASE `98 bpm · avg 135.8` full-opacity dots; new `Max HR 174 bpm · avg 136`, muted dots + peak line, two-swatch legend, today's dot present; table and other cards unchanged | right: same as desktop, no label or touch-target drift in the changed card |

### Outside the change
none

### Done-when
- `ChartSeries.muted` + dots at `partialOpacity`, activeDot and legend readable — met: E3 red on removal; `activeDot`
  carries no `fillOpacity` (`TimeSeriesChart.tsx:439,454`); legend-swatch assertion + desktop PNG
- `trailingMax`/`trailingPeakLine`/O(N) deque `trailingMaxes` cached in `chartPoints`, skipping null days — met:
  E5/E6/E7/E17/E19/E20/E21 red on removal; real code skips null days (E24 green on real code); 800-day test green
- Vitals spec two series + `completeDaysOnly` + `headlineAvgDecimals: 0`; `metricsOf` never `maxHrPeak7`; table column
  unchanged — met: E9/E10 red; `metricsOf` reads `s.source` deduped (`wellnessFamilies.ts:307`); column at `:261`
  outside the diff
- Opt-in props; `headerText` excludes `>= headlineBefore` from latest and mean, null when none, dots/sr-only rows kept;
  `??` decimals; `WellnessPage` → `WellnessView` forwarding — met: E1/E2/E4/E8/E16/E18 red
- Red-first Vitest tests — met: every new test went red under its own mutation (E1-E10, E24); claim's BASE run
  (12 failed) consistent
- Falsifier experiment — met: this round, E1 and E5 red as the brief asks
- `make visual` green; greps at `pages.spec.ts:21,37`, `scenarios.spec.ts:26`; only the 2 PNGs change — met:
  `make visual ONLY=wellness-vitals` 2 passed 2 skipped; full 86-shot run is the claim's; PNGs judged above;
  `git diff --stat` shows exactly those two
- `make check` then `make check-task` green — pending: check green per claim (not redone); check-task runs after the
  finding is fixed

### Observations
none

### Not reviewed
the full 86-shot `make visual` and the 1241-test SPA suite (focused gate and the four touched test files re-run
instead); nothing outside the diff's scope touched.

## Round 2 — 28cd1319 (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-applied round 1's escape mutation — `if (value !== null)` → `!== undefined` in `trailingMaxes`'s
filter (`WellnessView.tsx:123`, the `dates.push` copy, not the identical one in `trailingMeans`) — and ran
`WellnessView.test.tsx`; I expected the new pinned test to go red, and it did: `1 failed | 47 passed`, Nov 4's row
rendered `170` where the brief says `—`, exactly the defect E13 escaped on. Flipping the new assertion to that mutant
output goes red on real code, so the pin holds the correct side. `28cd131` is a pure reformat of the fixture array;
the two commits touch no production line, so round 1's rows E1–E24 still name every branch the diff adds.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | re-applied round 1's E13: `if (value !== null)` → `!== undefined` in `trailingMaxes` (`WellnessView.tsx:123`), ran `WellnessView.test.tsx` | Done-when 2 | caught: the pinned peak test red — `expected ['Wed, Nov 4','—','170'] to deeply equal ['Wed, Nov 4','—','—']`, 1 failed, 47 passed; the null day is now counted by the mutant and the suite sees it |
| E2 | flipped the new test's row-4 expectation to the mutant's output (`"\u2014", "170"`, `WellnessView.test.tsx:351`), real code | fix: WellnessView.test.tsx:351 | caught: red on real code (`expected ['Wed, Nov 4','—','—'] to deeply equal [..., '170']`) — the assertion pins the skip direction, not an echo of the code |
| E3 | `git diff f9100ea..28cd131`: the prettier commit | fix: WellnessView.test.tsx:342 | equivalent: the fixture array is reformatted to one line, no value, assertion or name changed; 48 green on real code before and after |

### Findings
none

### Outside the change
none

### Done-when
- `ChartSeries.muted` + dots at `partialOpacity`, activeDot and legend readable — met: unchanged since round 1
  (E3 red on removal); no production line differs from b6b7b10
- `trailingMax`/`trailingPeakLine`/O(N) deque `trailingMaxes` cached in `chartPoints`, skipping null days — met:
  this round E1 red on the mutant (the null skip is now pinned: 3 readings + a null day → `—`); round 1's E5/E6/E7/
  E17/E19/E20/E21 unchanged
- Vitals spec two series + `completeDaysOnly` + `headlineAvgDecimals: 0`; `metricsOf` never `maxHrPeak7`; table
  column unchanged — met: unchanged since round 1 (E9/E10 red)
- Opt-in props; `headerText` cutoff and `??` decimals; `WellnessPage` → `WellnessView` forwarding — met: unchanged
  since round 1 (E1/E2/E4/E8/E16/E18 red)
- Red-first Vitest tests — met: the new pin went red on the mutant (E1) and its flipped form red on real code (E2);
  48 green on real code at 28cd131
- Falsifier experiment — met: round 1's E1/E5 as the brief asks; this round re-applies the escape
- `make visual` green; greps at `pages.spec.ts:21,37`, `scenarios.spec.ts:26`; only the 2 PNGs change — met:
  unchanged since round 1; `git diff --stat b6b7b10..HEAD` shows only `WellnessView.test.tsx`, no shot changes
- `make check` then `make check-task` green — met: `make check` GREEN at 28cd131 per the claim, test-only diff and
  the touched file re-run green here; pending: `make check-task` runs after this GO

### Observations
none

### Not reviewed
the full 86-shot `make visual` and the full SPA suite (the diff is test-only; the one touched file re-run twice);
`make check-task` runs after this GO.