# M2.6 — falsifier

## Round 1 — c9f1f56 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In my worktree (`/private/tmp/autonomics/Autonomics/worktrees/falsify`, at c9f1f56) I applied six
mutations the implementer did not list, ran the matching tests, and restored each one. I expected every one to turn a
test red, and all six did:
(A) `stats_and_body` summary fetched with `privacyCheck: false` → `PrivacyProtectedSummariesShouldNotBeStoredAsync` and
`StatsAndBodyShouldNotAskForTheDateRange…(privacyProtected)` red;
(B) `GarminSessionService.AccessAsync` ignores a newer stored token after a 401 →
`RefreshRejectedWithAStaleTokenShould…`
and `ConcurrentRefreshRejectedShouldRefreshOnceAsync` red;
(C) `OpenAsync` resets `_refreshUsed`, so the socialProfile refresh no longer counts → `SocialProfileRefreshShouldUse…`
red;
(D) the validator's `||` before the `CLUSTER=rancher-desktop` check becomes `&&` → 6 `GarminBaseUrlsValidatorTests`
cases red (Development/Staging hosts and the local cluster in Production);
(E) the stop drops the refused refresh's `GarminAccess` → both cases of `AForcedRefreshThatIsRefusedShouldStop…` and
`ResultsShouldNeverPrintSecretsAsync` red;
(F) a 5xx also stops the session → stub `OtherFailuresShouldFailOnlyThatCall(500/503)` and the MockGarmin
`ServerErrorShouldFailOnlyThatCallAsync` red.
After the restore the worktree had no changes, and every suite at HEAD was green.
### Findings
none blocking.
### Done-when
- Failing-example grep: met. `git grep -n -E "IGarminConnectClient|download-service" -- src` lists the interface, the
  session's download path, the registration, the component test and the stub tests.
- `GarminConnectClientMockGarminTests`: met. All 8 named tests exist. The theory compares each key against
  `GarminSamples.Read(...)` from disk with `JsonNode.DeepEquals`. Request paths are literals with garminconnect line
  comments. `RefreshRejectedAsync` is called exactly once (`Received(1)`). Gear asserts `userProfilePk=90000000001`.
- Stub tests in `GarminConnectClientTests`: met. They cover 204/null/blank, verbatim text, BOM, cf-mitigated, 403 HTML,
  transport, timeout, cancel, privacyProtected, the `stats_and_body` failure/204/no-average cases plus the amendment
  short-circuit theory, socialProfile without a name (including a `userName` sentinel, so no fallback), gear without
  pk, non-zip download, refused forced refresh and `ResultsShouldNeverPrintSecretsAsync`. Garmin.Tests: 229 passed,
  0 failed (`dotnet test --project src/Autonomics.Garmin.Tests --no-build`).
- Key-list test against `resources/samples/garmin/metrics/`: met (`DailyEndpointsShouldBeTheSampleDirectories`).
- 4 `RefreshRejected*` tests: met. Mutation B turned two of them red. `--filter-class "*GarminAuth.*"` in
  Autonomics.Tests: 43 passed.
- `ConnectClientShouldBeOneInstanceAsync`: met. GarminAuthStateComponentTests: 11 passed, including the Development +
  garmin.com `OptionsValidationException` test.
- No changes under tools/, deploy/, db/ or ClientApp: met as amended. The only task files there are `ProbeRunner.cs`,
  `ProbeParityTests.cs` and `deployment-local.yaml`, all three named by Amendment 2. tools/check.* and tools/tests are
  other workflow commits.
- `make check` / `make check-task`: not re-run by me (make check-task is the implementer's step after the stamp).
  Unpiped runs of MockGarmin.Tests (103) and GarminProbe.Tests (25) were green.
- Amendment 2 suppressions: met. The diff adds no `#pragma warning`, `SuppressMessage`, `NoWarn` or `.editorconfig`
  change.
### Observations
- `GarminConnectSession` attaches a `StepResult` with `Outcome = Success` to three `Failed` results: the summary
  non-object (`summary.Step`, line 215), the dateRange non-object (`range.Step`, line 226) and `PrivacyProtected`
  (`masked`). M2.7 logs that step next to the failure, so a log line can say "Unexpected" and "success" together. The
  brief does not set the step outcome, so this is informational. M2.7 may want `StepOutcome.Unexpected` there.
- `AutonomicsWebApplicationFactory` comment "The defaults are the real Garmin hosts" is stale: there are no defaults
  now. The real hosts reach the test host through `appsettings.Production.json`, because the factory runs as
  Production. The override is still needed and works.
- `ProbeRunner.cs` now hardcodes the three real garmin.com origins in tool code. Amendment 2 requires this for the
  user-only `make garmin-probe`, so it is not counted as the "real host default in code" bypass.
- The local manifest points at `mock-garmin.autonomics.svc.cluster.local`, which no manifest defines yet. This is
  known, and the brief names that host. Until it exists, local Garmin calls fail on DNS instead of reaching Garmin.
- Building a `/tmp/...` worktree trips CS1591, because `/tmp` is a symlink and `.editorconfig` sections do not match
  `/private/tmp` paths. Build from `/private/tmp/...` instead. This is environment only and not a task defect.
### Not reviewed
`GarminHttpHandlerFactory.CreateConnect` behaviour (the brief says never to call it in a test); I read it only against
§5. I did not cross-check the route table against the garminconnect 0.3.3 source lines myself: I relied on the brief's
table and the literal test. I did not run `make check-task` or the e2e/deploy path.
