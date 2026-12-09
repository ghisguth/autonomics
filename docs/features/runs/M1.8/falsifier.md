# M1.8 — falsifier

## Round 1 — dfad67c (first pass; task commits 4f3ddf8 f23f5e9 b6c9170 49d5107 c9d2a9a 02ca1f7)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I swapped column mappings in the falsify worktree: in `WeeklyRollups.Wellness`/`Body`,
`LoadAerobicHigh` took the mean of `LoadAerobicLow`, `SleepScore` the mean of `ReadinessScore`, `CalfRightCm` the last
`CalfLeftCm`; in `RollupStore`, `ReadinessScore = e.SleepScore`, `LoadAnaerobic = e.LoadAerobicHigh`,
`CalfRightCm = e.CalfLeftCm`. I expected RollupsTests or the Summary/Weekly component tests to go red; all six
survived (Autonomics.Analytics.Tests 218/218, Summary+Weekly component tests 16/16). A throwaway test of
`WeeklyRollups.Calculate(9999-12-27, 9999-12-31, …)` threw `ArgumentOutOfRangeException`.

### Findings
1. Most wire columns of `/api/weekly` and part of `/api/summary` are mapped twice
   (store → `WellnessDay`/`BodyReading`, calculator → DTO) with no test pinning them: weekly
   `sleepScore readinessScore bodyBatteryDrained loadAerobicLow loadAerobicHigh loadAnaerobic`
   (and `stressAvg` beyond null) and 22 of 26 body columns are never asserted; through the store,
   `readinessScore`, body battery, the three loads, `activeKcal`, `vigorousMinutes` and every body column but
   `weightKg bodyFatPercent waistCm bmi` are never read back. A copy-paste swap ships a wrong weekly table to
   M1.14 silently. — mutate any line named above, then
   `dotnet test src/Autonomics.Analytics.Tests` and the Summary/Weekly component classes: all green — smallest fix:
   one RollupsTests case giving every wellness and body column a distinct value (one day, one reading) and asserting
   each DTO member, plus one component test that inserts one `daily_wellness` row and one body row with distinct
   values in every column and asserts each member of `wellness` and `body` (and the summary averages).
2. (work, minor) `GET /api/weekly?from=9999-12-27&to=9999-12-31` answers 500: `monday.AddDays(6)` (and the loop's
   `AddDays(7)`) overflow `DateOnly.MaxValue`; a 0001-01-01..9999-12-31 request also builds about 521,000 weeks. —
   throwaway test above — smallest fix: clamp `sunday`/the loop at `DateOnly.MaxValue`, or have `DateRange` reject an
   out-of-bounds or over-long range with a 400 field error, with a test.

### Done-when
- RollupsTests — met: Monday for every weekday incl. Sunday, clipped first/last week, empty middle week, null vs 0
  sums, moving fallback, VO2 skip nulls, kinds for every archive key plus null, midpoint rounding all present; 218/218.
- Summary/WeeklyComponentTests — met: inclusive ends, 400 missing/bad/reversed, 503, body last by time then seq;
  16/16 in my worktree at HEAD's test code (mutants above included, which is finding 1).
- WireContractTests + wireContract.test.ts — met per the claim (3/3, 26/26); not re-run by me.
- Real archive — met per the implementer's quoted output (load 4601.9 vs POC 4602 at its precision); not re-run (no
  deploys or real-data access from the falsifier).
- API.md §6 "Summary and weekly contract (exists)" (API.md:102) and ANALYTICS.md §7 clipping, zero vs null, kinds,
  defects (2)-(4) — met.
- `make check` then `make check-task` — check GREEN per claim; check-task runs after this verdict.

### Observations
- `DateRange` lives in `Autonomics/Controllers`; when M1.21 lands it should reuse it, not add a second one (brief).
- The controller answers 503 before validating the range; fine by the brief, worth one line in API.md.
- The falsify worktree under `/tmp` needed `--no-incremental` from `/private/tmp` to copy Testcontainers; not a repo
  defect.

### Not reviewed
TS `types.ts` member-by-member against the DTOs (the contract tests cover it); the real-archive numbers themselves.

## Round 2 — 1cd3149 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the round-1 swaps and mutated each new guard in the falsify worktree at 1cd3149:
`WeeklyRollups` `SleepScore` from `ReadinessScore`, `CalfRightCm` from `CalfLeftCm`, the calendar-end `break` made
dead (`< 0`); then `RollupStore` `ReadinessScore = e.SleepScore` and `DateRange` `>= MaxDays` turned into `> MaxDays`.
I expected each to go red; all did: analytics 3 failed of 221 (EveryWellnessColumn, EveryBodyColumn,
RangeThatEndsOnTheLastDay), component 2 failed of 20 (ReadEveryColumnIntoItsOwnMember, the 3660 boundary case
2016-11-29). The unmutated tree is restored and clean.

### Findings
none

### Done-when
- Round-1 finding 1 (column mappings) — fixed: distinct-value tests for all 15 wellness and 26 body members in the
  calculator, and a reflection test through the store; both kill the swaps above.
- Round-1 finding 2 (calendar end) — fixed: 9999-12-27..9999-12-31 answers 200 (component) and the calculator returns
  one clipped week; the loop guard is tested.
- Other items unchanged since round 1 (met there); `make check-task` runs after this verdict.

### Observations
- API.md says "A range of 3660 days or more is `400`", but the code rejects `to - from >= 3660`, i.e. 3661 or more
  inclusive days (the test accepts 2016-11-30..2026-12-07, which is 3660 days in the API's own `days` sense). Suggest
  "more than 3660 days" to match the test name and the error text.
- The range cap is a contract rule beyond the brief (disclosed by the implementer); the report should name it under
  behaviour changes, and M1.21 should share `DateRange` so both routes keep one cap.

### Not reviewed
the registry and brief commits in the range (not task code).
