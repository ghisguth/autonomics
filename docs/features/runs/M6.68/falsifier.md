# M6.68 — falsifier

## Round 1 — bcf08add (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I ran the brief's falsifier experiment (drop the `_backfillNewest = run` set in `MarkChainAsync`) in the
scratch worktree and expected the chunk-2 409 test to go red; it hung instead. Isolating it: the clean (unmutated) test
also hangs via `--filter-method` (3/3), yet the whole class passes via `--filter-class` — the pause-entry signal fires
before the pause timer is registered, so the test's one clock advance can be lost and the job parks forever.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | dropped the `_backfillNewest = run` set from `MarkChainAsync` (scratch worktree); ran the chunk-2 409 test alone via `--filter-method` | bug class: `SyncService.cs:418` — the 409 naming a run that is not the job's newest, via the newest-write the fix adds | caught: the run hung before the assertion, exposing the hang (Finding 1) rather than the intended red; the red itself is the implementer's `/tmp/m668-red.log` (`already.Run.Id should be 2L but was 1L`). The other paths into the defect (a 409 in a pause naming the newest finished run; chunk 1 naming chunk 1) are pinned by the class's first test, green in E3/E4 |
| E2 | clean (unmutated) worktree; same single test via `--filter-method` | Done-when 2 — the signal wait must never hang | caught: hung again (3/3 with E1), so the hang is not caused by the mutation (a data-only `_backfillNewest` change cannot affect chunk-2 control flow); it is the signal ordering |
| E3 | clean worktree; whole class via `--filter-class` (the Done-when command) | Done-when 5 — both test classes green | caught: passed 19/19, so the hang is timing-dependent — cold single-test isolation loses the race, the warm class run wins it |
| E4 | whole class and `*SyncComponentTests` in the main repo (Done-when command) | Done-when 5 — both test classes green | caught: 19/19 and 86/86 passed at HEAD |
### Findings
1. The new signal-based wait can hang the test forever. `PauseAsync` calls `SignalPauseEntered()` before
   `Task.Delay(pause, _time, stopping)` registers the pause timer (`src/Autonomics/Sync/SyncService.cs:430` vs `:436`),
   so a test that advances the fake clock right after the pause signal can lose the advance: `FakeTimeProvider.Advance`
   fires only already-registered timers, and a timer registered after the advance is due at now+pause, never fired by
   that one advance. The job stays parked, chunk 2 never starts, and the un-timeouted `WaitForBackfillAsync(2, 1, …)`
   (`src/Autonomics.ComponentTests/SyncBackfillComponentTests.cs:145`; the same pattern at `:173`, `:460`, and in
   `AdvanceUntilDoneAsync` `:519-527`) hangs until the test-level timeout. Reproduced 3/3 via `--filter-method` in the
   scratch worktree (E1/E2; the clean run proves it is not the mutation); the warm whole-class run wins the race
   (E3/E4). The old `AdvancePauseAsync` retried the advance (up to 5×), which was robust to a lost advance; the
   single-advance design regressed that, and the brief's known trap says the waits must "never hang." —
   in `/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.68`,
   `dotnet test --filter-class '*SyncBackfillComponentTests' --filter-method '*BackfillDuringChunkTwo*'`
   hangs after "Sync run 1 (Backfill) Succeeded" — smallest fix: register the pause timer before signalling, i.e. in
   `PauseAsync` read `pause`, create `var waiting = pause > TimeSpan.Zero ? Task.Delay(pause, _time, stopping) : null;`,
   then `SignalPauseEntered();`, then `await waiting` (catch `OperationCanceledException` as now); the signal then
   proves the timer is registered and one advance per proven pause is deterministic.
### Outside the change
none
### Done-when
- Chunk start sets `_backfillNewest` beside `_running`; a 409 during chunk 2 answers `Running` with chunk 2's run;
  red-first pins it — met (code): `MarkChainAsync` now always sets `_backfillNewest` (`SyncService.cs:418`) and the
  chunk-start call names it (`:381`); `BackfillDuringChunkTwoShouldBe409WithTheRunningChunkAsync` asserts
  `Id`/`Trigger`/`Status`. The red-first is the implementer's `/tmp/m668-red.log` (`Id should be 2L but was 1L`); my own
  drop-the-set probe hung before the assertion (Finding 1), so the red rests on that log plus code reading.
- Tests wait on a service signal; no clock advance past the cool-down without a wait proving the job is parked — NOT
  met: the tests do wait on `WaitForBackfillAsync`, but the pause-entry signal fires before the pause timer is
  registered, so the single advance can still be lost and the wait can hang forever (Finding 1); the brief's "never
  hang" trap is violated under cold/isolated timing.
- A test with `Sync:BackfillPause` > 0 proves no pause follows the last chunk — met (code):
  `NoPauseShouldFollowTheLastChunkAsync` awaits completion with the clock unmoved after the chunk-2 signal (a following
  pause would time out the 60 s completion wait) and asserts a manual sync starts at once (gate released). It shares the
  Finding-1 hang window at its pause-1 advance, but its no-pause logic is sound.
- Stale class summary replaced — met: the new summary describes the chunk walk, the pause, and the 409 naming the
  running chunk / newest finished run, matching the code.
- `dotnet test … '*SyncBackfillComponentTests'` and `'*SyncComponentTests'` green; `make check` green — met at HEAD:
  re-ran 19/19 and 86/86 in the main repo and 19/19 (whole class) in the worktree; `/tmp/m668-check.log` shows
  `check: GREEN`. Caveat: the suite can hang under cold/isolated timing (Finding 1).
- Falsifier experiment (drop the `_backfillNewest` set — the 409 case goes red) — not cleanly demonstrated by my run:
  the probe hung before the assertion (Finding 1); the red is the implementer's red-first log.
- `make check-task` green; no deploy — n/a for the falsifier (the implementer runs `make check-task` after a GO; nothing
  deploys).
### Observations
- The 31-minute advance at `SyncBackfillComponentTests.cs:413` is the pre-existing rate-limit cool-down test (the
  backfill job has already ended before it); it is not a blind backfill advance and is untouched by this diff.
- `WaitForStatusAsync` now polls only a manual run's row, not backfill-job state; the DB-poll race the brief targeted
  is gone.
### Not reviewed
- Whether `--filter-method` also hangs in the main repo (only the worktree was tested); the worktree evidence (clean
  hangs via `--filter-method`, passes via `--filter-class`) already attributes the hang to timing, not the mutation.
  `make check-task` and a full `make check` re-run were not repeated here (the implementer's logs and my targeted runs
  stand in).

## Round 2 — 44022f3e (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-applied every round-1 probe at 44022f3e and swept the other paths into the hang defect: the
dropped-`_backfillNewest` mutation (round 1: hung before the assertion; now: red at the assertion), the isolated hang
test (round 1: 3/3 hung; now: 3/3 passed), a 1 ms cap mutation (fails with `TimeoutException`, so the cap is a real
fail-don't-hang path), the order-swap mutation back to signal-before-timer (fails with `TimeoutException` after the
60 s cap, so the fix's ordering is what removed the race), and a zero-pause probe (no timer, no signal: the wait still
fails bounded). Both Done-when classes re-run green at HEAD.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | dropped the `_backfillNewest = run` set from `MarkChainAsync` (worktree); ran the chunk-2 409 test alone via `--filter-method` | Done-when 1 (the brief's falsifier experiment) | caught: red at the assertion `already.Run.Id should be 2L but was 1L` in ~15 s; round 1's same probe hung before the assertion (Finding 1), so the red is now cleanly demonstrated; file restored |
| E2 | clean worktree at 44022f3e; the same single test via `--filter-method`, 3 runs | Done-when 2 — the signal wait must never hang | caught: 3/3 passed in ~11 s each; round 1 hung 3/3 in the identical setup, so the timer-before-signal ordering removed the race |
| E3 | mutated `WaitForStageAsync`'s 60 s cap to 1 ms (worktree); ran the chunk-2 test alone | Done-when 2 (trap: "the waits must time out or complete on stop, never hang") | caught: the test fails with `System.TimeoutException` in ~10 s — the cap is a real fail-don't-hang path, not decoration; file restored |
| E4 | moved `SignalPauseEntered()` back before `Task.Delay` creation, i.e. the pre-fix ordering (worktree); ran the chunk-2 test alone | bug class: `SyncService.cs:427-446` — signal-before-timer, the path into the hang this fix removes | caught: the test fails with `System.TimeoutException` after the 60 s cap (~70 s total) — a lost advance reproduces without the fix's ordering, and the cap turns it into a bounded failure instead of round 1's hang; file restored |
| E5 | set the chunk-2 test's harness to `backfillPause: "00:00:00"` (worktree); ran it alone | bug class: `SyncService.cs:427-446` — zero pause: no timer is created and no signal fires, the other path into a never-proven signal wait | caught: the wait fails with `System.TimeoutException` after the 60 s cap (~70 s) — a pause that never comes fails bounded, never hangs. The remaining paths are inert: a stop mid-pause signals before the cancellable await, so the waiter always sees it (shutdown test green in E6); the chunk-start signal has no timer to lose; file restored |
| E6 | whole class via `--filter-class '*SyncBackfillComponentTests'` at HEAD (worktree, clean) | Done-when 5 — both test classes green | caught: 19/19 passed (50 s) |
| E7 | `--filter-class '*SyncComponentTests'` at HEAD (worktree, clean) | Done-when 5 — both test classes green | caught: 86/86 passed (25 s) |
| E8 | read the implementer's fresh logs `/tmp/m668-check2.log` and `/tmp/m668-hang-1..3.log` | Done-when 5 (`make check`), claim check | caught: `check: GREEN` at 04:54 local and 1/1 passed in each hang-scenario log, matching the claim |
### Findings
none
### Outside the change
none
### Done-when
- Chunk start sets `_backfillNewest` beside `_running`; a 409 during chunk 2 answers with chunk 2's run;
  red-first pins it — met: E1's probe goes red at the assertion (round 1 hung before it); the class test asserts
  `Id`/`Trigger`/`Status` and is green (E6).
- Tests wait on a service signal; no clock advance past the cool-down without a wait proving the job is parked;
  the waits never hang — met: the pause timer is registered before the signal (E4 proves the ordering is load-bearing;
  E2 is 3/3 in isolation where round 1 hung 3/3); all 14 stage waits go through the capped `WaitForStageAsync`
  (E3 proves the cap fails the test instead of hanging it; E5 proves even a never-arriving signal fails bounded);
  `AdvanceUntilDoneAsync` keeps its 5 s/60 s caps; every advance in the class is preceded by a stage wait.
- A test with `Sync:BackfillPause` > 0 proves no pause follows the last chunk — met: unchanged from round 1
  (`NoPauseShouldFollowTheLastChunkAsync` awaits completion with the clock unmoved); green in E6.
- Stale class summary replaced — met: unchanged from round 1; the summary matches the code.
- Both test classes green; `make check` green — met: E6 19/19 and E7 86/86 re-run in my worktree at HEAD;
  `/tmp/m668-check2.log` shows `check: GREEN` (fresh, after 44022f3e).
- Falsifier experiment (drop the `_backfillNewest` set — the 409 case goes red) — met: E1 demonstrates it cleanly
  at HEAD.
- `make check-task` green — the implementer runs it after this GO (not a falsifier step); nothing deploys.
### Observations
- With `pause == 0`, `PauseAsync` no longer signals pause entry (pre-fix it always signalled). The only consumer is
  `WaitForBackfillAsync`, every backfill test uses the 10-minute pause, and `SyncComponentTests` never starts a
  backfill — inert; informational.
- The registry line `rejections: {tests: 1}` follows the registry's documented convention (header line 16; sibling
  rows carry the same field).
### Not reviewed
none