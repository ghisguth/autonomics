# M2.9 — falsifier

## Round 1 — 46e4347 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made three changes in the worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify` and
expected each one to turn a named test red.
(A) In `SyncController.TriggerAsync`, the `Started` branch awaited `started.Completion` and answered with it. I
expected the `started` case of the outcome Theory to fail and `StartedShouldAnswerBeforeTheRunCompletesAsync` to fail.
The Theory went red (`status` expected `running`, got `succeeded`). The "answers before completion" test never
finished: it hung until I killed it after 4 minutes.
(B) I changed the trigger to `SyncTrigger.Manual`. The suite reported total 8, failed 3: all three Theory cases
caught it through `Triggers.ShouldBe([Schedule])`.
(C) In `sync-e2e.sh`, step 7 read `.[0].status` instead of the row selected by id. `test_manifests` went from 22 OK to
1 failure (`test_passes_when_the_triggered_run_succeeded`, which got `ended 'failed'`). Then I removed the
`trigger_kind != schedule` check: all 22 tests stayed green (see Observations).
### Findings
none blocking.
### Done-when
- InternalSyncComponentTests: met. It covers 202 plus the body (id, status and trigger) for Started, AlreadyRunning
  and Skipped, exactly one `Schedule` call, 401 three times with zero calls (missing token, wrong token, empty token
  configured), and 503 `WithoutDatabase`. The stub test is gone from `ApiComponentTests`. Mutations A and B are red.
- test_manifests additions: met. They cover the prod rawYaml after patches, the mock prod profile emptying both
  lists, the prod files free of `mock-garmin`, `Garmin__BaseUrls` and `Sync__`, the local base URLs equal to the
  Service origin, the CronJob POST URL (marked passes-at-base with a reason), and exit 2 with no stub calls for
  `production` and for no argument. Every `skaffold deploy` line has `-a`. I re-ran it at HEAD: Ran 22 tests,
  OK.
- `make check-batch` ends with `ok    sync run … succeeded`: not verifiable here. This is the orchestrator's live
  deploy. I traced the path statically: login awaits `StartAsync(CatchUp)`, so the running row exists before step 3
  polls. CoolDown applies only after RateLimited or Blocked failures, so the scheduled run after the catch-up is not
  skipped. Each wrapper holds the lock and exports `AUT_LOCK_local_cluster`, so the nested lock in sync-e2e.sh does not
  deadlock. If `e2e.sh` or `deploy.sh` is called with `production` and no `prod` argument, the context guard
  exits 2.
- `make check` / `make check-task`: the implementer runs these after the stamp.
### Observations
- `StartedShouldAnswerBeforeTheRunCompletesAsync` hangs instead of failing when the route awaits the completion
  (mutation A). A regression would still be caught, because the Theory goes red, but it would stall `make check-task`.
  Bounding the call would fix it, e.g.
  `client.SendAsync(...).WaitAsync(TimeSpan.FromSeconds(10), ct)`.
- No test covers the `trigger == "schedule"` check in sync-e2e.sh step 5. If the check is removed, all tests stay
  green. A fixture log with `"trigger":"catchUp","status":"running"` that is expected to FAIL would cover it.
- The three Theory cases all return id 41. AlreadyRunning and Started are told apart only by the completion mutation,
  not by the body.
- `/tmp` vs `/private/tmp`: the worktree builds only through the `/private/tmp` path. Through `/tmp`, the
  `.editorconfig` severities are not applied, which gives SA1633 and CS1591 errors. This is a note on the environment,
  not on this task.
### Not reviewed
I did not run the real in-cluster sync-e2e, and I did not do a `docker build` of the mock image. Mock behaviour under
`ASPNETCORE_ENVIRONMENT=Development` is not checked beyond the `/health` probes.
