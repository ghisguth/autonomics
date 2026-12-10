# M1.48 — falsifier

## Round 1 — 5d982ff7 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M1.48` I made seven mutations, one at a time. (1) DailyTable
`rows.reverse()` in place: the DailyTable render-twice test and the VO2 phases test went red. (2) DailyTable back to
`rows.map`: 4 red (DailyTable, Body, Wellness, VO2 phases). (3) `columnLabels` computed on the reversed sessions:
3 strength tests red, including the two-sessions-on-one-day test. (4) Strength session table back to ascending: 3 red.
(5) Weekly back to `weeks.map`: 1 red. (6) Runs `sessions.reverse()` in place: the runs no-mutation test went red.
(7) Matrix columns ascending: 4 red. I also put the BASE versions of the four source files back under the new tests:
17 failed out of 545, which matches the claim.
### Findings
none
### Done-when
- Red vitest for Wellness, Body, weekly, runs and strength first rows, the matrix's first column and
  Δ kg after Exercise — met: 17 red at BASE source (Body, DailyTable, Wellness x2, weekly, runs x4,
  strength x8), all green at HEAD.
- No mutation (renders twice) — met: DailyTable, runs and strength render-twice tests; in-place mutations (1), (6)
  went red.
- `make check` — met: I reran it in the lane, `check: GREEN`; full vitest 545 passed.
- Amendment: cells looked up by `activityId` (kept); `columnLabels` on ascending sessions (mutation 3 proves the test);
  the VO2 phases are newest first (test updated). Scope: the diff touches only the 10 listed files. Every other
  `<table` in the SPA (HR zones, throttle strip, chart hidden tables) is out of scope by the brief.
### Observations
- In the strength matrix only `Exercise` is sticky (bg-surface, z-10), so when the table scrolls sideways `Δ kg` slides
  under `Exercise` like any other column. Nothing overlaps at rest. The Amendment says Δ kg "must not slide under
  Exercise", but the only other reading is to make Δ kg sticky, and the brief rules that out. The implementer checked
  at 500 px, not at 375 px.
- The Body/Wellness "newest first" tests render once, so on their own they would not catch an in-place reverse. The
  DailyTable test catches it.
### Not reviewed
- The visual check at 375 px (headless minimum 500 px); I did not open a browser.
