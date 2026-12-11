# M3.4 — falsifier

## Round 1 — 036875c1 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I built `Autonomics.EndToEndTests` (`-p:EndToEndTestsEnabled=true`) in my worktree and ran
`SettingsShouldRoundTripAndBeRestoredAsync` against a throwaway fake settings server
(`/tmp/autonomics/Autonomics/falsify-M3.4-fake/fake.py`) in four modes. I expected: `ok` green; `noop` (PUT answers 200
but stores nothing, i.e. the verify step sees the wrong value) red with the restore PUT still sent; `restorefail` red
on the restore; `bothfail` red with both failures. All four happened: `ok` total 1 failed 0; `noop` red on
`stored["throttle"]["minimumSignals"] should be 3` and the server saw PUTs `[3, 2]` (restore sent); `restorefail` red
on `EnsureSuccessStatusCode` 500; `bothfail` red with `AggregateException` holding the `put.StatusCode` Shouldly
failure and the restore `HttpRequestException` (neither hidden). With `updatedAt: null` the test skips and the server
saw 0 PUTs (D1). `ReprocessStabilityTests` without `AUTONOMICS_E2E_LOCAL` skips and sends 0 requests. I also put BASE's
`tools/check.py` and `deploy/skaffold-verify.yaml` under HEAD's tests: all 3 `DeployE2eSummaryTest` cases and the new
`test_manifests` case FAIL; at HEAD `test_check` + `test_manifests` run 205 tests, OK (lane). Removing the
`summary[0] == 0` clause turns `test_missing_or_zero_summary_fails` red.

### Findings
none blocking.

### Done-when
- ReadModelTests, one per GET route plus a 400 per range route — met by reading: the 12 routes of the brief (8 object
  routes with keys, 3 list routes, `api/body`), 7 range-route 400s, plus Amendment 1 (`no-cache` shell, `immutable`
  hashed asset). Test count 3 + 20 + 5 + 1 + 5 = 34 matches the claimed total.
- SettingsRoundTripTests capture/toggle/verify/restore in `finally`, failures reported together — met: fake-server
  experiment above (all four modes behave as the brief demands).
- 400 tests without a write — met by reading the controllers: reprocess validates before `RunAsync`, FitIndex answers
  400 for a form without `file` after reading it, hr-zones validated before append; the FitIndex change from a JSON
  body to an empty multipart form (404 from `[Consumes]`) is a test-side correction, no production change.
- ReprocessStabilityTests local only, gate proven — met: `LocalOnlyTests` (fail-closed on null/""/"0"/"true"),
  skip with no request on my run; `skaffold diagnose` with a minified kubeconfig per context (as `deploy.sh`/`e2e.sh`
  build it): rancher-desktop `-p verify` and `-p prod,verify` show `AUTONOMICS_E2E_LOCAL "1"`; production with
  either profile list does not. `days` in `WellnessResponse` is sparse, so the non-empty assertion is meaningful.
- `make e2e` green with ReprocessStabilityTests run — claim only: the in-cluster Job is deleted by skaffold and
  `logs/deploy.log` (15:00) predates it (total 3). `make check-batch` re-runs it and now enforces the count.
- Deliberately wrong expected value turns the settings step red — met by substitution: the `noop` fake-server mode is
  exactly a wrong value in the verify step and goes red (no cluster run; main may still require one).
- `check_deploy` reports the e2e summary after the marker — met: against the real
  `/private/tmp/autonomics/Autonomics/logs/deploy.log` it gives `(3, 0)` (ignoring the unit `total: 1451`) and INFO
  `end-to-end 3 tests, 0 failed` + the `ok    sync run 23 succeeded` line; no ANSI codes in the log.
- `make check` / `make check-task` / `make check-batch` — not re-run here (gates after this round).

### Observations
- Replacing the marker `rpartition` with the whole text keeps all `DeployE2eSummaryTest` cases green: the
  `[autonomics-e2e]` prefix in the regex already excludes the unit summary, so the marker is untested defence in depth.
- `BodyShouldAnswerWithJsonAsync` accepts any JSON node; `api/body` returns an array, so `JsonArray` like the list
  routes would be tighter. `api/export/markdown` (GET) is not covered; the brief's list does not name it.
- The restore uses the test's cancellation token: a cancelled run leaves the toggled `minimumSignals` stored.
  `CancellationToken.None` for the restore would close that.
- `SettingsPutShouldReject…` and the hr-zone 400 test would write on production if validation ever regressed (as the
  brief designed); the hr-zone body uses a past `validFrom`, so a regression would 409 or append a historic profile.
- `tools/check.py` is edited, inside the brief's Scope (`check_deploy` only); no suppressions added.

### Not reviewed
The 34-test cluster run itself (not reproducible without `make e2e`); `make check` not re-run.

## Round 2 — e887b69e (NEW ROUND after make land)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I checked out e887b69e in my worktree, rebuilt `Autonomics.EndToEndTests` and re-ran the round-1
fake-server experiment. I expected the same outcomes as in round 1, and got them: `ok` green; `noop` red on
`minimumSignals should be 3` with the restore still sent (PUTs `[3, 2]`); `bothfail` red with an `AggregateException`
that holds both the `put.StatusCode` failure and the restore 500. Without the variable, `ReprocessStabilityTests`
skips and sends 0 requests. In the lane, `test_check` + `test_manifests` run 205 tests, all OK.
`git range-diff db52b00c..036875c1 627805e0..e887b69e` shows all 7 commits `=` (identical patches).

### Findings
none blocking.

### What main brought into the Scope (M1.45)
- `BodyMeasurementDto.WeightTrendKg` (new nullable field). `BodyController` is unchanged, so the range 400 for
  `api/body` is unaffected. `BodyShouldAnswerWithJsonAsync` asserts only 200 and a JSON node, so it is unaffected too.
- `WellnessStore` now computes the trend at read time from every scale reading with `date <= lastDay`, using
  `WeightTrend.Calculate`. That is a pure EWMA over `(MeasuredLocal, WeightKg)`, with no clock and no "now". Two reads
  of the same `from`/`to`, separated by a reprocess that rebuilds the same rows from the same raw data, give the same
  trend values. So the `ReprocessStabilityTests` body equality still holds, and it now also covers the new field. It
  can go red only if the reprocess is not deterministic, which is the point of the test.

### Done-when
Unchanged from round 1. The cluster run (`make e2e` / `make check-batch` with 34 tests) is still the implementer's
claim and the remaining gate.

### Observations
Same as round 1 (`BodyShouldAnswerWithJsonAsync` could assert `JsonArray`; the marker parse has no test of its own).

### Not reviewed
The cluster run; `make check` not re-run (claimed green).
