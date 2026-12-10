# M1.21 — falsifier

## Round 1 — 986a362 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I set `Vo2Trend.MinPhaseDays` to 4, then 6 and 7, in a throwaway worktree and ran `Vo2TrendTests`;
I expected red because the brief needs a 4-day phase absorbed; all 14 tests passed for 4, 6 and 7. Only 8 went red.
Other changes went red as they should: annotation window end made exclusive (`r.Date < end`, 5 red);
`GetDaysAsync` upper bound made exclusive (4 component tests red); body lower bound made exclusive (2 red).
I also ran the real POC code (`merge_phases`/`absorb_micro_phases` imported from `analyze_vo2.py`, :122-167
verbatim, pandas 3.1.2 from the FitnessHealth venv) on scenarios A and B. Every golden mean and slope matched within
1e-9 and the phases matched exactly: A P0-9/I10-60/D61-79, B P0-6/D7-16/I17-23.

### Findings
1. The `< 5` micro-phase threshold is not tested at its boundary. The only absorbed micro phase is 3 days long
   (`CalculateShouldAbsorbAFourDayPhaseIntoItsLeftNeighbourOnATie`, plateau 14-16; its own comment says "3 days").
   A `MinPhaseDays` of 4, 6 or 7 leaves the suite green.
   Shown by: set `MinPhaseDays` to 4, then run `dotnet test src/Autonomics.Analytics.Tests`.
   Smallest fix: add a POC-golden scenario where a 4-day phase is absorbed (left on a tie) and a 5-day phase stays.
   Pandas is available as `../FitnessHealth/.venv/bin/python`, so the golden can come from real pandas. Then
   rename or fix the 3-day test.

### Done-when
- Vo2TrendTests — NOT fully met. The goldens are confirmed against real pandas, and the following are present:
  ±0.5 boundaries, gap interpolated by day, no trailing fill, null without readings, null-skipping annotations.
  But "a 4-day phase absorbed left on a tie" is a 3-day phase, and the threshold boundary is unproven (finding 1).
- WellnessComponentTests / BodyReadComponentTests — met. 23/23 passed locally. The range-bound changes went red.
- WireContractTests + vitest wireContract.test.ts — met. Autonomics.Tests filter: 11 passed; vitest: 48 passed.
- API.md §6 "Wellness and body contract (exists)" (API.md:177) — met. ANALYTICS.md §9 cites `:28-61` and `:122-167`
  and gives both fixes (ANALYTICS.md:250-253) — met.
- `make check` / `make check-task` — not re-run here (`make check-task` runs after GO).

### Observations
- The test name says "FourDay" but the absorbed phase is 3 days.
- The brief claims pandas is not installed, but the FitnessHealth venv has pandas 3.1.2. The scratch script could run
  the POC's real :122-167 lines.

### Not reviewed
- The deployed curl example (no deploy). Postgres collation of `kind` ordering beyond the committed tie test.

## Round 2 — e345e79 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the round 1 change: `MinPhaseDays` set to 4, 6 and 7 at e345e79, one at a time.
I expected red; 4 failed the new 4-day tie test, and 6 and 7 each failed the new 5-day keep test.
I also changed the tie rule `left >= right` to `>`: the 4-day and 3-day tie tests both failed.
Unmutated, the suite is 16/16 green.
I ran the real POC (`analyze_vo2.py` functions, pandas 3.1.2 venv) on both new inputs.
For the 4-day input it gives P0-7, I8-16, P17-20, D21-29 before absorption and P0-7, I8-20, D21-29 after.
For the 5-day input it keeps P0-5, I6-16, P17-21, D22-29. Every asserted StartMean and EndMean matches to the printed
float64 digits.

### Findings
none

### Done-when
- Vo2TrendTests — met. A 4-day phase is absorbed left on a tie between neighbours of 9 days each, a 5-day phase is
  kept, and the goldens match real pandas. The other items were confirmed in round 1.
- WellnessComponentTests, BodyReadComponentTests, WireContractTests, vitest, API.md, ANALYTICS.md — met in round 1.
  e345e79 touches only `Vo2TrendTests.cs`.
- `make check` / `make check-task` — for the implementer after this GO.

### Observations
none

### Not reviewed
- The deployed curl example (no deploy).
