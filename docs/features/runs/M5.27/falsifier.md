# M5.27 — falsifier

## Round 1 — dde1a289 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated each key line of the fix in the scratch worktree `falsify-M5.27` and re-ran the named test
each time. I expected the four brief experiments to turn their tests red exactly as the brief predicted, and the
class to stay green at HEAD. All four did turn red with the predicted failure, the Amendment's three rules each held
under mutation (gate release, plan-before-pause, skipped result), and the class was 12/12 green twice; but the
in-loop `_running = finished` survived removal — no test reads `_running` during a pause after the first chunk — and
a full-class run exposed a load race in the two new pause tests that can fail correct code: the skipped test ended
with 2 rows when the Expired script landed before the second chunk was planned.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `CanChain` ignores `Status` (worktree) | Done-when 6 (experiment a) | caught: rate-limit test — `first.Status` was Skipped (the job walked on into the cool-down skip prelude), not Failed |
| E2 | `CanChain` drops the stored-something condition | Done-when 6 (experiment b) | caught: stored-nothing test — 12 rows instead of 1; the chain walked to `from` storing nothing |
| E3 | `_backfillJob` guard made inert (registration removed) | Done-when 6 (experiment c) | caught: 409 test — the second request started a second job (`SyncStarted`) and orphaned the first job's planned row |
| E4 | pre-loop `_running = finished` dropped | Done-when 6 (experiment d) | caught: 409 test — `Run.Status` was Running, not Succeeded |
| E5 | gate held across the pause (release/reacquire removed) | fix: gate release across the pause (Amendment 1) | caught: manual-during-pause test — the route answered 409, not 202 |
| E6 | pause moved before planning the next chunk | fix: plan-before-pause order (Amendment 2) | caught: 409 test — `planned` stayed 1, not 2 |
| E7 | `finished = skipped` dropped | fix: skipped prelude as the job result (Amendment 3) | caught: skipped test — the job ended Succeeded, not Skipped |
| E8 | in-loop `_running = finished` (SyncService.cs:278) dropped | fix: SyncService.cs:278 | escaped: full class green for the mutation (the one failure, the skipped test's 2 rows, is finding 2's load race — the same test passes alone under the mutation and `_running` cannot reach the row count). No test reads `_running` in a pause after the first chunk, so Decision (3)'s "updated after every chunk" is untested for chunks 2+ |
| E9 | D1 + D2 re-run at HEAD in the main tree | Done-when 1, 2 | caught: chain test 1/1 green; class 12/12 green |
### Findings
1. The in-loop `_running = finished` (SyncService.cs:278) is untested: E8 removes it and no test notices. A backfill
   409 during the pause after chunk 2+ would carry the planned next chunk's `running` row instead of the newest
   finished run, contradicting Decision (3) and the updated `SyncAlreadyRunning` doc. Smallest fix: extend
   `BackfillDuringAPauseShouldBe409WithTheNewestRunAsync` to a `from` needing three chunks (e.g. 2026-09-20): 409
   during the first pause as now, advance, poll `planned == 3`, a second 409 asserting `Run.Id` is the second run's
   id and `Status` Succeeded, advance, assert three windows — or ask for an Amendment.
2. The two new pause tests race the job's planning of the second chunk: both act (set `Session.Status = Expired` /
   POST manual) the moment row 1 leaves `running`, before the job has planned prelude 2. Under load the Expired
   setting can land before prelude 2's auth read — the prelude is skipped, the job ends with 2 rows, the count
   assertion fails while the Skipped status passes (observed: the full-class run under E8, "CountAsync should be 3L
   but was 2L"; the mutation is unrelated — the test passes alone under it).
   `AManualSyncDuringAPauseShouldRunNormallyAsync` has the same shape: a POST before the gate release answers 409.
   Smallest fix: poll `planned == 2` — the 409
   test's own pattern in the same file — before acting in both tests.
### Outside the change
none
### Done-when
- 1. chain test passes — met:
  `dotnet test --project src/Autonomics.ComponentTests --filter-method '*BackfillShouldChainEveryChunk*'`
  1/1 green at dde1a289.
- 2. class green (12 tests) — met:
  `dotnet test --project src/Autonomics.ComponentTests --filter-class '*SyncBackfillComponentTests'`
  12/12 green at dde1a289; see finding 2 — the two pause tests can flake green code under load.
- 3. the four falsifier experiments — met: E1-E4 each turned its named test red (table above).
- 4. visual baselines none — met: `git diff 8248a18..8e06594 --stat` shows no ClientApp path and no PNG.
- 5. `make check` then `make check-task` green — `make check` not re-run here (expensive; the claim reports green at
  HEAD); `make check-task` is the orchestrator's after the stamp.
### Observations
- `_backfillJob` is assigned after `Task.Run` starts the job (SyncService.cs:177): a job that somehow finished
  before the assignment would leave the field stale and every later backfill answering 409. The window is one
  statement wide and the Amendment prescribed the shape; informational.
- If `PauseAsync` ever threw a non-cancellation exception, the loop's released gate plus the `finally` release would
  double-release the semaphore; `Task.Delay` throws only `OperationCanceledException` (caught) in practice;
  informational.
- The `pause > TimeSpan.Zero` guard protects a negative pause (`Task.Delay` would throw); no test exercises a
  negative value — the default and the zero case are exercised.
- `BackfillShouldStopWhenARunStoredNothingAsync` carries a `passes-at-base` waiver (a single-call stop test cannot be
  red at Base); E2 proves it red under the exact mutation the brief names, so the waiver's reason holds.
### Not reviewed
- `make check` as a whole (the claim reports green; I re-ran the two test commands and all experiments).
- The shutdown path (a stop during the pause) has no test; code review only: the stopping token reaches `Task.Delay` and
  the loop
  condition, and `RunAsync` finishes the row with `CancellationToken.None`.

## Round 2 — d429c421 (re-check of round 1)
**CODE:** GO
**TASK:** GO
**Experiment:** I re-ran both round-1 defect experiments at the new HEAD (fix commit 49be545 is test-file only; the
registry reject on
top touches none): removing the in-loop `_running = finished` now turns the 409 test red — the second 409 answers
`Running`, the
finding-1 gap is closed — and widening the plan-before-pause window by 300 ms keeps the class 12/12 green while
reverting the skipped
test's poll to `count == 1` reproduces the round-1 race deterministically (`3L but was 2L`), so the new `planned == 2`
polls are
exactly what closes it. The four brief experiments (a)-(d) each turned their named test red and both Done-when commands
are green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | in-loop `_running = finished` (SyncService.cs:278) dropped, 409 test run | fix: SyncService.cs:278 (round-1 finding 1) | caught: the second 409 answered `SyncRunStatus.Running` — `second.Run.Status.ShouldBe(SyncRunStatus.Succeeded)` red |
| E2 | pre-loop `_running = finished` dropped, 409 test run | Done-when 6 (experiment d), pre-loop half | caught: the first 409 answered `Running` — `already.Run.Status` red |
| E3 | `CanChain` ignores `Status`, rate-limit test run | Done-when 6 (experiment a) | caught: `first.Status` was not the expected status (chain walked on into the skip) |
| E4 | `CanChain` drops the stored-something condition, stored-nothing test run | Done-when 6 (experiment b) | caught: the test went red — the chain no longer stops at the empty run |
| E5 | `_backfillJob` registration dropped, 409 test run | Done-when 6 (experiment c) | caught: the second request was `SyncStarted` — a second job started during the pause |
| E6 | `Task.Delay(300, CancellationToken.None)` before the in-loop `PrepareAsync` (window widened), full class run, tests unchanged | fix: SyncBackfillComponentTests.cs:130,161 (round-1 finding 2) | caught: 12/12 green — the `planned == 2` polls absorb the widened window |
| E7 | E6's delay kept, skipped test's poll reverted to `count == 1`, test run | fix: SyncBackfillComponentTests.cs:161 (round-1 finding 2) | caught: `CountAsync should be 3L but was 2L` — the round-1 race reproduced deterministically; the poll is what closes it |
| E8 | Done-when commands at HEAD: chain test, then the class | Done-when 1, 2 | caught: 1/1 green; 12/12 green at d429c421 |
### Findings
none
### Outside the change
none
### Done-when
- 1. chain test passes — met:
  `dotnet test --project src/Autonomics.ComponentTests --filter-method '*BackfillShouldChainEveryChunk*'` 1/1 green at
  d429c421.
- 2. class green (12 tests) — met:
  `dotnet test --project src/Autonomics.ComponentTests --filter-class '*SyncBackfillComponentTests'` 12/12 green;
  finding 2 is closed
  deterministically (E6/E7), not by luck.
- 3. the four falsifier experiments — met: E1-E5 each turned its named test red; both halves of `_running = finished`
  are pinned
  (pre-loop via the first 409, in-loop via the second).
- 4. visual baselines none — met: `git diff dde1a28..49be545 --stat` shows `SyncBackfillComponentTests.cs` only; no
  ClientApp path, no PNG.
- 5. `make check` then `make check-task` green — `make check` not re-run here (the diff since the reviewed dde1a28 is
  test-file only,
  production unchanged and reported green in round 1); `make check-task` is the orchestrator's after the stamp.
### Observations
- Residual theoretical window in `AManualSyncDuringAPauseShouldRunNormallyAsync`: the POST is gated on row 2's insert,
  but `_gate.Release()`
  runs a few instructions after that insert — a POST landing exactly between them would answer 409. The poll is the fix
  round 1
  prescribed; E6 ran the class under a widened window with no occurrence. Informational.
- E4's first form (`== ... || == ...`) tripped IDE0078 in the worktree build; rewritten as a pattern — an analyzer
  working as intended.
- Round-1 observations (`_backfillJob` assigned after `Task.Run`; `PauseAsync` double-release on a non-cancellation
  throw) stand
  unchanged; production code is untouched since round 1.
### Not reviewed
- `make check` as a whole (claim reports green; the reviewed diff is test-file only).
- The shutdown path (unchanged since round 1; code review only).
