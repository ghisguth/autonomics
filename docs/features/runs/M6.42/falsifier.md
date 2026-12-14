# M6.42 — falsifier

## Round 1 — 9170b1c5 (first pass)
**CODE:** n/a (T1)
**Class:** —
**TASK (M6.42):** GO
**TASK (M6.43):** GO
**TASK (M6.44):** GO
**TASK (M6.45):** GO
**Experiment:** In `/tmp/autonomics/Autonomics/worktrees/falsify-M6.42` I re-ran each
brief's falsifier mutation against the new test and expected each to go red.
(M6.42) Re-added `when (!cancellationToken.IsCancellationRequested)` on the
keep-pending catch: `ACancelledLoginWithAFailedWriteShouldStillKeepTheTokensPendingAsync`
failed with `Shouldly.ShouldAssertException : state.Status` (was `Expired`, matching
the claim). (M6.43) Deleted the fast-path return so every `GetStateAsync` queues on
`_gate`: `AStatusReadShouldNotWaitOnAnInFlightRefreshAsync` failed after the 5s
`WaitAsync` timeout. (M6.44) Restored the request token in
`ReprocessProfileRangeAsync`'s profile-list read (parameter and all three call
sites): `DeleteHrZoneShouldReprocessEvenWhenTheRequestDisconnectsAsync` failed in
236ms (the `OperationCanceledException` escape, matching the claim). (M6.45) Moved
`<Suspense>` back outside the shell in `App.tsx` and removed it from `AppShell`:
`App.lazy.test.tsx` failed: `Unable to find an element with the text: Autonomics`
(the whole shell replaced by the fallback,
matching the claim). All four mutations reverted (`git restore`); at HEAD all three
new .NET tests pass and `make test-client` is green in the worktree.
### Findings
1. none
### Done-when
- M6.42: new compound test fails at Base and passes after the fix — met: red
  reproduced via the mutation above (equivalent to Base); passes at HEAD.
- M6.42: `dotnet test src/Autonomics.Tests` green — met:
  `total: 229, failed: 0, succeeded: 229` in the worktree.
- M6.42: `when` clause re-added turns the new test red — met: quoted in the
  Experiment paragraph.
- M6.43: new test red under the unconditional gate — met: 5s timeout reproduced;
  passes at HEAD.
- M6.43: `dotnet test src/Autonomics.Tests` green — met: 229/229 (same run as
  M6.42).
- M6.44: new test fails at Base and passes after the fix — met: red reproduced via
  the mutation; passes at HEAD.
- M6.44: `dotnet test src/Autonomics.Tests` green — met: 229/229.
- M6.45: new test red with the boundary above the shell — met: reproduced, exact
  claim message.
- M6.45: `make test-client` green — met: `Test Files 76 passed (76), Tests 1023 passed (1023)` in the worktree.
- `make check` / `make check-task` green — claimed GREEN at each commit;
  `check-task` is the implementer's gate after this pass and was not run here; no
  PNG in `git diff ba999f9a..HEAD --stat` (no Visual baselines line needed), no
  images added, no analyzer suppressions or `tools/check.*` edits in the diff.
### Observations
- M6.42/M6.43 touch `src/Autonomics.Tests/GarminAuth/FakeGarminAuthStore.cs` (new
  `OnRead` hook) although the briefs say "Do not touch: anything else"; the file is
  test infrastructure for the service under test (same folder, consumed only by
  `GarminSessionServiceTests`), so this reads as in scope for a reasonable reader.
- M6.44 removed the now-unused request-token parameter from two private methods
  although the brief said "Keep the signature"; the alternative (keep and ignore)
  fails the build under IDE0060, so the removal is forced by the repo's own
  analyzer settings and changes no public API.
- The falsifier worktree's `node_modules` symlink caused a dual-React resolution
  failure ("Invalid hook call") unrelated to the change; replaced with an APFS
  clone and the suite is green there.
### Not reviewed
- `make check` itself (claimed green per commit; not re-run here) and
  `make check-task` (implementer's gate).
