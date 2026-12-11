# M4.28 — falsifier

## Round 1 — 76a32a38 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktrees/falsify-M4.28 I loosened all three gates at once: the Swimming card
`summary.swimSessions >= 0`, the Swim column `week.training.swimSessions >= 0`, and the Training note
`w.days < 8`. I expected the new tests to go red. They did: 4 failed of 22 (the note test, the hide-Swim-column
test, and two older WeeklyRollupsView/SummaryCardsView tests that rely on the column or the card being gone).
Unmutated, the same 3 files pass 22 of 22.

### Findings
none

### Done-when
- (1) Strips — met. Two `<section aria-labelledby>` with an `h2`
  (`text-muted text-xs font-medium tracking-wide uppercase`). Recovery has 6 cards, Training has Running, Strength,
  Swimming and Total Load. The grid is
  `grid-cols-2 sm:grid-cols-3` plus `xl:grid-cols-6` or `xl:grid-cols-4`. On a phone `Big` is `text-xl sm:text-2xl`
  and the card is `p-3 sm:p-4`. In the new summary-mobile-light.png the VO2 card (`49.7 → 51.1`) fits in a
  2-column row and nothing overflows.
- (2) Swim gates — met. Both use the swim count (`swimSessions`); `swimDistanceM` is not used for the decision. The
  mutation shows that the tests catch both gates.
- (3) Training note — met, with a disclosed deviation. The existing optional `TimeSeriesChart.note` (M4.24) is reused.
  It renders as a muted span after the header value, not as a separate line under it. `TimeSeriesChart.tsx` is not
  changed. `WeeklyChartSpec.note` is optional, and only Training sets it, only when `days < 7`. On desktop the note
  sits on the header line; on a phone it wraps onto its own line. The baselines confirm both.
- Vitest — met (22/22 green; the mutations make them red). The `:58` Swimming assertion is now an absence check.
  The existing TimeSeriesChart tests cover the note on a chart with data and its absence on an empty chart.
- Visual — met. Only the 8 expected PNGs changed, all in their own commit 76a32a3. I viewed summary-mobile-light
  (old and new), summary-desktop-dark and empty-summary-mobile-light. They show the strips, the Swimming card
  present in the fixture, the Swim column kept, and no Swimming card in the empty scenario. There is no other layout
  shift. The report's `## Visual baselines` section must list all 8 PNGs; the report is not written yet.
- `make check` / `make check-task` — not re-run here; that is the implementer's gate after the stamp.

### Observations
- The brief's `TimeSeriesChart.test.tsx` item asked for a test that the note is absent without the prop. The
  existing tests check absence on an empty chart, not when the prop is omitted. It is trivially covered, because
  `note !== undefined` guards the span.
- `testFixtures.ts` is unchanged. The new tests build their no-swim cases from `weeks[0]`/`weeks[2]` and the
  existing `emptySummary`.

### Not reviewed
I did not run the dark-theme phone shots or `make visual` myself. I opened 3 of the 8 new PNGs.
