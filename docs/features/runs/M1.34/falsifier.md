# M1.34 — falsifier

## Round 1 — 8fa1d801 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverse-applied the three production hunks (StrengthProgression, ReprocessController,
RunClassificationSettings) in my worktree; I expected every new test red; 2 strength tests (0.1 and 0.7), 3 classifier
cases (Long, Long Beach Running, Place - LongRun) and all 4 new 400 cases went red. I then moved the year bounds
inward (`<= FirstYear or >= LastYear`); all 3 inclusive-bound 200 cases went red. For parity I put a proxy in front
of the deployed main app that rewrites `/api/strength` sessionsPerWeek with the lane formula (22 sessions,
2026-08-14..2026-11-18, 97 days -> 1.6): with the lane yaml
`compared 5130 match 4993 rounding 19 explained 118 unexplained 0`, exit 0, the entry counted as explaining
`strength - sessionsPerWeek poc 1.8 api 1.6`; with the entry
removed `unexplained 1`, exit 1. So the keyed entry is needed and its key matches.
### Findings
none
### Done-when
- (1) one session in a 90-day range -> 0.1, red at base — met: the new test fails with the hunk undone; spanDays
  asserted unchanged (1 and 8); SPA test and API.md §6 updated; keyed `strength/sessionsPerWeek` entry with
  `key: "-"`, kind deliberate; parity via proxy as above (the lane app itself was not started by me).
- (2) 400 for years outside 1900-2200, before anything is rewritten — met: ReprocessComponentTests 20/20 pass at
  HEAD, the 4 new reject cases (half-open `from` 1899-12-31, `to` 9999-12-31 alone) go red without the guard and
  assert no projected rows; bounds inclusive, proven by the off-by-one mutation.
- (3) "Long Beach Running" not long by name, "Long run" / "long-run" still are — met: RunClassifierTests, red
  without the pattern change; ANALYTICS.md §4 corrected.
- Report on saved production run-classification rules — not yet checkable (report not written); the implementer's
  stated line (saved `app_settings.run_classification` keeps its own copy of the old pattern) is right per the code.
- `make check`, `make check-task`, report, `make end-task` — after this pass, not mine to run.
### Observations
- Against the deployed main app (before this lane is deployed) `make parity` exits 1 with
  `unused explanation: strength sessionsPerWeek -`; expected until the lane is deployed, worth a line in the report.
- The yaml `why` cites ANALYTICS.md §6, but §6 does not mention the cadence or list this as a POC defect not carried;
  only API.md states the new divisor.
- The new reject cases do not assert the error field (`from` / `to`); the claim names it.
- The SPA test only changes an unasserted input value (7 -> 0.1); it cannot fail on the formula, which is fine.
- The claim says 37 reprocess component tests; `--filter-class "*ReprocessComponentTests"` runs 20 here.
- Analytics tests 374/374 pass at HEAD in my worktree.
### Not reviewed
Vitest and `make check` not re-run; the lane app itself not started against the local database (proxy used instead).
