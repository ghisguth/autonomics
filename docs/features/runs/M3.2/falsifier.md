# M3.2 — falsifier

## Round 1 — 661ef62 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In a worktree of 661ef62 I made 14 production mutations in two builds and ran the targeted component
classes. I expected every new test to go red against its own target. Every one did, and no test failed for an
unrelated reason. Batch 1 (121 tests, 13 failed): `Math.Clamp(limit, 1, 200)` changed to `0, 200` turned
`LimitZeroShouldBeClampedToOneRunAsync` red. Changing the `/swagger` redirect to `/swagger/v2` turned the swagger
theory row red. Mapping an unlisted `GET /api/unlisted` made the inventory test fail with "Mapped but not in the
inventory: [GET api/unlisted]". Changing the readyz predicate tag to `readyx` turned both readyz rows red. Mapping
`AlreadyConnected` to 422 turned the new login and mfa rows red. `DatabaseProbe` returning `Unreachable` turned both
status notConfigured rows red. Dropping the `ThrottleController.GetAsync` 503 branch turned the 503 theory rows for
`api/throttle` (both shapes) red. Adding `[ApiExplorerSettings(IgnoreApi = true)]` on `GetRunsAsync` turned both
OpenAPI rows red ("api/sync/runs is missing"). Batch 2 (66 tests, 14 failed): dropping the 503 branch of
`SyncController.GetRunsAsync`, of `FitIndexController` uploads and of `SettingsController.PutHrZoneAsync` turned those
503 rows red in both shapes. `OrderBy` instead of `OrderByDescending` turned the limit, no-limit and limit=0 sync-runs
tests red. Changing the `/autonomics/swagger` redirect to drop the prefix turned its row red. Unmapping `/healthz`
turned both healthz probe rows red, and the inventory test failed with "In the inventory but not mapped:
[* healthz]". So the inventory test catches extra and missing routes in both directions. With the mutations reverted,
5 classes (EndpointInventory, SyncRuns, Api, GarminAuth, Settings) gave 208/208 green.
### Findings
none
### Done-when
- EndpointInventoryComponentTests with a static inventory and its six tests — met. The inventory lists 41 entries,
  including M1.35's `PUT api/settings/hr-zones/{validFrom}`. The guard is a two-way set comparison (both directions
  proven above). The 503 theory covers every needs-database entry in both shapes and asserts the status and
  `application/problem+json`. Range routes carry `?from=&to=`, the internal route carries the token and the upload is
  multipart. Binding is proven because the PUT and POST rows answer 503, not 400. The OpenAPI test checks both document
  URLs. Probes cover livez, readyz and healthz in both shapes, and `/health` has its own JSON test asserting `self`.
  Readyz fails when a check fails. Swagger answers 302 with no auto-redirect.
- StatusWithoutADatabaseShouldReportNotConfiguredAsync — met (both shapes; red under the probe mutation).
- SyncRunsComponentTests — met. It covers limit=2 newest first with every field, no limit, limit=0 clamped, limit=abc
  400 and empty `[]`, in both shapes where the brief asks.
- WithoutDatabase() removes ISettingsStore — met at BASE already. `git grep RemoveAll<ISettingsStore> e1bb042a` hits
  `AutonomicsWebApplicationFactory.cs:115`, and `SettingsComponentTests.cs:581-588` (503) already exists at BASE. The
  brief's own falsification condition holds, so leaving it unchanged is correct.
- AlreadyConnected rows (M2.21 is done at BASE) — met. Both theories have them, and they go red under the 422
  mutation.
- Every new test red at BASE or a new route — these are coverage tests of existing behaviour, so the substitute is the
  mutation evidence above. The report must say this per test.
- make check / make check-task — not run by me (the implementer runs them after the stamp).
- Scope: `git diff --stat e1bb042a` touches only `src/Autonomics.ComponentTests/` (3 files plus 2 new) and one
  `API.md` §2 row under decision A. There is no production code change.
### Observations
- Replacing the sync-runs `Problem(...503)` with a bare `StatusCode(503)` stays green. `[ApiController]` turns a
  status-code result of 400 or more into ProblemDetails, so the media-type assertion cannot tell the two apart. This
  is framework behaviour, not a test defect.
- Not mutated: the `self` check name behind `/health`, and the framework's 400 for `limit=abc`.
- The brief folds `health` into `ProbesShouldAnswerUnderBothPathsAsync`. The implementer split it into
  `HealthShouldReportEveryCheckAsJsonAsync`, which is equivalent.
### Not reviewed
I did not mutate every one of the 22 needs-database controller 503 branches; I mutated four representative ones
(throttle, sync/runs, fitindex upload, settings PUT hr-zones).
