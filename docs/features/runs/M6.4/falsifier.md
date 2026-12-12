# M6.4 — falsifier

## Round 1 — c8cff5ce (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made three mutations in `worktrees/falsify-M6.4` of `DailyWellnessProjector.cs`, one at a time,
each followed by the `DailyWellnessProjectorTests` class run and a restore: (1) removed the `StressAvg` guard; (2)
turned the `SleepStressAvg` guard from `>= 0` into `> 0`; (3) removed the `SleepStressAvg` guard. I expected (1) and
(3) to fail the -1/-2/-0.5 cases and (2) to fail the 0 case. That is what happened: (1) 3 failed of 38 (-1, -2, -0.5);
(2) 1 failed of 38 (`value: "0"`); (3) 3 failed of 38 (-1, -2, -0.5). Unmutated HEAD: 38 of 38 pass.
### Findings
none
### Done-when
- Theory `ProjectShouldTurnGarminNegativeStressSentinelsIntoNull` (-1, -2, 0 kept; both columns) — met: the cases
  assert on the row projected from a sentinel payload, and mutations 1 to 3 turn it red.
- Fractional `-0.5` gives null — met: the `-0.5` case fails under mutation 1 (the unguarded value rounds to -1).
- `Version` is 3, the asserts say 3 — met: diff of `DailyWellnessProjector.cs:16` and the test at :498-499;
  `ReprocessComponentTests.cs:86` updated too. No other daily-wellness version-2 assert is left (grep of `src/`; the
  remaining `== 2` asserts are the activity and body projectors).
- ANALYTICS.md §1 notes — met: both rows say a negative value (-1/-2 "no reading") is `null` and name Version 3.
- Local reprocess — met: a read-only count on Rancher Desktop gives `stress_avg < 0` 0, `sleep_stress_avg < 0` 0,
  `projector_version <> 3` 0, of 3462 rows; this matches the claim (`dailyWellnessRows` 3462).
- Report section `## Production step after deploy` — pending by workflow (written after this verdict); not checked.
- `make check` / `make check-task` — `make check` claimed green; `make check-task` runs after the stamp.
### Observations
- The `-0.5` case cannot tell a guard on the rounded integer from one on the raw decimal: both give null. A `-0.4`
  case (rounds to 0; kept as 0 by the rounded guard, null by a raw guard) would pin the brief's "guard the rounded
  integer" trap. `SleepStressAvg` is guarded on the raw decimal (it is not rounded), so -0.4 there gives null while
  `StressAvg` gives 0; harmless, Garmin sends integer sentinels.
- `ReprocessComponentTests.cs` is outside the brief's Touch line; the change is the version assert the bump requires.
### Not reviewed
Component and end-to-end suites (left to `make check-task`); no image or baseline was added.
