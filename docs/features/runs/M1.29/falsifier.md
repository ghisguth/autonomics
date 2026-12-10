# M1.29 — falsifier

## Round 1 — 34fee46b (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** In `seriesDot` I deleted `&& rows[i].day !== row.day` from `joined` (so a reading on the same day counts
as a joined neighbour) and ran the chart and summary suites. I expected a red test, because Design 3 makes the same-day
rule the guarantee that "two equal readings on one day never vanish". All 82 tests stayed green. A scratch render showed
what the mutation does: a line with Aug 10, then two readings on Sep 15, has dots at cx `58, 632, 632` at HEAD and only
`58` with the mutation, so both Sep 15 weigh-ins disappear. The same scratch file showed a second problem at HEAD
itself: a same-day pair in the middle of a line (Aug 10, Aug 11, Aug 11, Aug 12) gets no dot at all. Other mutations
each turned a test red: tick dedupe removed, `ticks` prop removed, gap rows disabled, bar/single-day pad set to 0,
weekly `stepDays` 1.

### Findings
1. (work) A same-day pair inside a line gets no dots, which contradicts Design 3: "Rows on the same day stay adjacent
   and connect, and both get a dot (a same-day pair is treated as isolated for `isolatedDot`)". `seriesDot` hides the
   dot whenever a neighbour on another day has a value, so with Aug 10, Aug 11 ×2, Aug 12 the two Aug 11 readings draw
   as one plain vertex. With equal values, nothing shows that there are two readings. To reproduce: render a `line`
   series with that data and count `.recharts-line-dot`. HEAD gives `[]`. Smallest fix: in `seriesDot`, also draw
   the dot when `rows[index-1]` or `rows[index+1]` is on the same `day` and has a value for `s.key`.
2. (tests) Nothing tests the same-day dot rule for line series. The mutation above, which drops the isolated Sep 15
   pair completely, passes every test. Smallest fix: add a `TimeSeriesChart.test.tsx` case for a `line` series with an
   isolated same-day pair (expect 2 dots sharing a cx) and one for a mid-line same-day pair (expect 2 dots). Both must
   go red under the mutation.

### Done-when
- 1 : 35 ratio, shared cx, unique ticks: met. The test "places readings on the calendar…" asserts on rendered cx. The
  mutation that removes tick dedupe turns a test red, and so does the one that removes `ticks`.
- Line breaks at absent days: met. The test "breaks a line…" counts the `M` commands in the path. It goes red when gap
  rows are disabled.
- Band test updated to `Improvement: Aug 10–20`, `Decline: Aug 20–24`, `Between: Aug 11–16` with fills good, bad and
  neutral: met. Verified in the diff, and the test passes.
- Bars with `stepDays` 7: met. The bars have width > 0, x ≥ the left edge, and fill-opacity `1, 0.4, 1`. The test goes
  red when the domain pad is set to 0.
- Tooltip reads date and partial from the row, shows nothing on a gap row: met (`ChartTooltip.test.tsx`).
- `weeklyCharts.test.ts`: met. It checks the partial label, the unmarked full weeks, `stepDays` 7 and a 7-day week with
  no mark. It goes red when `stepDays` is 1.
- `calendar.test.ts` round-trips across both DST changes and the year end: met.
- Existing chart tests still pass: met. Full `npx vitest run src` in my worktree: 47 files, 457 tests, exit 0.
- `make check` / `make check-task`: `make check` is as claimed. I did not run it again. `make check-task` is still to
  come (the implementer runs it).

### Observations
- Two bar readings on one day draw on top of each other at the same x (scratch: `179.2/151` twice), so the smaller one
  is hidden. No body chart uses bars today, and the wellness daily bars have one row per day, so this is outside this
  task's data.
- The scope matches the brief. `BodyView`, `WellnessView`, `yDomain.ts`, the C# code and the wire contract are
  untouched.

### Not reviewed
I did not run the tooltip on hover in a real browser, so the nearest-row choice inside a 35-day gap is checked only by
the unit test of `ChartTooltip`. I did not inspect the hollow dot visually in either theme.

## Round 2 — ae901044 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** On ae901044, in my worktree, I mutated the new `sameDay` check in `seriesDot` three ways and ran the
chart and summary suites each time. Making `sameDay` always false turned "draws a dot for each of two readings on one
day of a line, after a gap and mid-line" red. Checking only the previous row turned it red. Checking only the next row
turned it red. I expected each mutation to break one of the two cases (after a gap, mid-line), and they did. I also
re-applied the round-1 mutation (drop `&& rows[i].day !== row.day` from `joined`). It now stays green (83/83), as it
should: `sameDay` already keeps the dot for every row that has a same-day neighbour, so the day check in `joined`
cannot change the result any more.

### Findings
none. Round-1 finding 1 (no dots on a mid-line same-day pair) is fixed: the new test expects 2 dots sharing a cx.
Finding 2 (no test for the rule) is fixed by the same test, which covers both cases and fails under each mutation above.

### Done-when
- All items from round 1 are still met. In my worktree at ae901044, `npx vitest run src` gives 47 files, 458 tests,
  exit 0.
- `make check-task`: still for the implementer to run.

### Observations
- `joined`'s `rows[i].day !== row.day` is now redundant because `sameDay` takes precedence (shown by the passing
  mutation). It is harmless, and you can drop it if you like.
- Unchanged from round 1: two bar readings on one day still overlap at the same x. No current caller's bar data has
  that.

### Not reviewed
none beyond round 1 (no hover in a real browser, no visual check of the hollow dot in either theme).
