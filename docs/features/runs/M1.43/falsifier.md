# M1.43 — falsifier

## Round 1 — 1ad1b495 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M1.43` I made four mutations. (1) In the projector, `LoadAnaerobicTargetMin`
read the `...TargetMax` key. (2) In `WellnessStore`, `AcuteLoadOptimalMin = e.AcuteLoadOptimalMax`. (3) In
`WellnessMetrics.Select`, `acwrStatus` returned `day.LoadBalanceFeedback`. (4) In `AutonomicsDbContext`, the column
names `acute_load_optimal_min` and `_max` were swapped. I expected each one to turn a test red. Mutations 1 to 3 did:
(1) failed 5 `DailyWellnessProjectorTests` (FillEveryColumn, FillTheTargetRangesFromTheCommittedSamples,
PickThePrimaryTrainingDevice in both key orders, ReadEachRangeFieldIndependently). (2) failed
`ReprocessDailyShouldServeTheSampleTargetRangesOnTheWellnessApiAsync` and
`GetWellnessShouldReadEveryColumnIntoItsOwnMemberAsync`. (3) failed `SelectShouldKeepExactlyTheNamedMemberForEveryKey`.
Mutation 4 survived: all 37 Wellness, Reprocess and SchemaMapping component tests passed. This is the existing harness
pattern, not new code (see Observations). The real mapping is correct.
### Findings
none blocking
### Done-when
- Projector tests (a)-(f) — met. Read the tests: samples are read by path with non-null asserts; old-device shape;
  baseline null, partial, wrong kinds and 52.5 -> 53; the flagged device in both orders; version 2. Mutation 1 is red.
- `WellnessMetricsTests.Full()` distinct values 40-54 — met; mutation 3 is red.
- Reprocess component test (15 sample values by path, sorted `metrics`, `acwr` null) and 53 keys — met; mutation 2 is
  red.
- Wire contract — met: `WireContractTests` 3/3 pass, `wireContract.test.ts` 54/54 pass; types.ts and testFixtures
  updated.
- `SchemaMappingTests` green — met (it ran in the mutation-4 run, so the real mapping passes it too).
- `make check` / `make check-task` — check-task is the implementer's next step. `make check` `history` fails on the
  subject of a81c55d ("storage, api, models: ..."). The lane cannot amend it; the orchestrator owns that call.
- Amendment: DATA-MODEL §7 migration line — present. No `api-wellness*` snapshots exist in the lane, so there is
  nothing to regenerate.
- Scope: every file in `git diff --stat` is in the brief's Touch list. Nothing from the Do-not-touch list is changed.
### Observations
- EF column-name swaps between two columns of the same type cannot be detected by any test. Both component guards
  write through the same EF entity they read back, so the round trip stays consistent. This holds for every
  `daily_wellness` column, not only the new ones. A raw-SQL seed in `GetWellnessShouldReadEveryColumnIntoItsOwnMember`
  would close it (backlog, not this task).
- The API.md family table introduces new family names: "Load balance targets", "(continued)", "(anaerobic)", "Acute
  load" and "HRV baseline". The brief placed these keys in "Load balance" and "HRV and recovery". The keys are all
  listed. Renaming the extra rows "Load balance (continued)" and "HRV and recovery (continued)" would match the brief
  and the existing "(continued)" style. Docs wording only; M1.44 owns the families.
### Not reviewed
I did not run the full C# suites or tsc myself; the implementer's claim covers them.

## Round 2 — 2075d786 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I compared the tree object of 1ad1b495 with HEAD 2075d786 and expected a mismatch if any file had
changed. Both are the same tree object (`git rev-parse <rev>^{tree}`), and `git diff --stat 1ad1b495 HEAD` is empty. So
round 1's four mutations and their results (three caught, the EF column swap survived as a known harness gap) apply
unchanged. History check: base f0893e0 is an ancestor of HEAD. The four subjects are `db:`, `analytics:`, `storage:`
and `docs:`, all valid areas. The old "storage, api, models:" subject is gone (a81c55d reworded to 97d9098).
### Findings
none
### Done-when
- Round 1's items carry over unchanged (same tree). The `history` blocker is gone: the subjects are now valid. The
  orchestrator reports `make check` green in the lane; I did not re-run it.
### Observations
- Same as round 1: the EF same-type column-swap gap and the API.md family names. Commit 97d9098 is a reworded
  replacement of a81c55d, so the lane branch history was rewritten. The orchestrator says the user did this.
### Not reviewed
make check (the orchestrator ran it); no code changed since round 1.
