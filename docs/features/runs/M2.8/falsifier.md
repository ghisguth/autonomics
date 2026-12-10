# M2.8 — falsifier

## Round 1 — f6d50f4 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the throwaway worktree I made 8 changes. (1) The controller logs the returned challengeId in the
MfaPending attempt line: I expected `SecretsShouldNeverReachResponsesLogsOrTraces` to go red, and it did. (2) The
over-length validation message echoes the first 12 characters of the value: I expected all 3 over-length
`InvalidBodyShouldBe400…` rows to go red, and they did. (3) A new throwaway test where the catch-up `StartAsync`
throws `TaskCanceledException`: the login escapes as an exception (500) instead of `200 connected`, because of the
`when (ex is not OperationCanceledException)` filter (see Observations). (4) `shouldInvalidateSyncResources` with
`>=` instead of `>`: "does not invalidate when nothing changed" went red. (5) The SyncNowButton `onSuccess`
invalidation removed: the 202 and 409 tests went red. (6) The password written to `sessionStorage`, and (7) the
challengeId written to `sessionStorage`: "keeps the password and the challenge out of storage…" went red both times.
(8) The Makefile `dev-server` recipe, which has no test: I ran its exact bash logic with the real
`dotnet run` MockGarmin and a stand-in for the API step. Health answered 200 before the API step, and port 5299 was
closed after the script exited, so the EXIT trap does stop MockGarmin.
### Findings
none blocking.
### Done-when
- Failing-example grep: met. `git grep … auth/garmin|HttpPost("sync/garmin|BaseUrls` lists the controller routes,
  `appsettings.Development.json` and `deployment-local.yaml:58-62`, the last two landed in M2.6 per Amendment 2.
  The body-logging grep exits 1. `git diff BASE -- config-map.yaml deployment-prod.yaml | wc -l` gives 0.
- GarminAuthComponentTests + SyncNowComponentTests (+ ApiComponentTests): met. 56/56 at f6d50f4 in the worktree.
  The tests cover every brief-named case, plus CatchUpStartFailure and LoginInDevelopmentShouldReachMockGarmin. The
  secrets test proves the sentinels flowed (fake saw them, at least 20 attempt lines, returned challengeId in a body,
  activities > 0) before it asserts they are absent.
- GarminWireTests, GarminBaseUrlsValidatorTests (M2.6, re-run), DevelopmentSettingsTests, WireContractTests: met.
  38/38.
- Vitest: met. 45 files and 424 tests pass. All brief-named files are present, and fetch is mocked via
  `vi.spyOn`.
- `make check` then `make check-task`: `make check` was green per the claim. `make check-task` runs after this GO,
  so it is not verified here.
- Scope: the diff stat stays inside the Touch list plus the scoped test helpers. `deploy/manifests`, `Sync/`,
  `GarminSessionService`, MockGarmin and `SyncRunStatus` are untouched.
### Observations
- `GarminAuthController.StartCatchUpAsync` catches `Exception … when (ex is not OperationCanceledException)`.
  Amendment 1 says "catch any exception". If the catch-up start throws an OCE, a login whose tokens are already
  persisted answers 500 (experiment 3). With the real `SyncService` and `CancellationToken.None` this is not
  reachable: `PrepareAsync` makes only DB calls, and nothing there cancels. So this is informational. If wanted,
  drop the filter or narrow it.
- `make dev-server` interleaves MockGarmin's Information log with the API's output. This is cosmetic.
### Not reviewed
I did not run the full `dotnet test` of the solution or `dotnet format` (they belong to `make check-task`). I did not
render the SPA in a browser (dark mode, `--scrim` visual). I only skimmed the prose of API.md, GARMIN.md and
LOCAL-DEV.md.
