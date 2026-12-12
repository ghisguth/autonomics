# M5.2 — falsifier

## Round 1 — ca6ce45e (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M5.2` I made five mutations, one at a time, and ran `CalendarComponentTests`
(and the wire tests for the last one). (1) `CalendarOptionsValidator` returns Success for any non-blank id. Expected
the unknown-id case to go red, and it did: `HostStartShouldFail...(zone: "Mars/Olympus")` failed, 1/6. (2) I removed
`.ValidateOnStart()` from the registration. Expected the three start-failure cases to go red. All 6 stayed GREEN: host
start still fails, because `SyncShutdownService` (an `IHostedService`) → `SyncService` → `LocalCalendar` resolves
`IOptions<CalendarOptions>.Value` at start (see Observations). (3) `SyncService` passes a hard-coded Los Angeles
calendar to `SyncWindow.Plan`. All 6 stayed GREEN: the component sync test starts from no history, so `DayOf` is never
reached. Only the unit `SyncWindowTests` Berlin case pins the parameter (see Observations). (4) I removed `timeZone`
from `wireContract.json`. C# `WireContractTests.WireContractShouldMatchTheModels` went red, and vitest
`wireContract.test.ts` went red (1 failed / 54). The implementer's undo experiment already covers the throttle, export,
status, sync-today and LocalCalendar mutations.

### Findings
none blocking.

### Done-when
- `Calendar:TimeZone` → `CalendarOptions` + validator, no code default — met. The missing, blank and unknown cases fail
  start with an `OptionsValidationException`. For an unknown id the log names the key and `(value: 'Mars/Olympus')`;
  for a blank id it says the key is required, with `(value: '')`. Mutation (1) proves the unknown-id test can fail.
  The valid-id path starts in the same class.
- `LocalCalendar` is a sealed instance class, a singleton built from the options, and the callers take it — met.
  `git grep -n "FindSystemTimeZoneById\|Los_Angeles" -- src tools ':!*Tests*'` shows only `LocalCalendar`'s own
  lookup, doc examples, the validator hint and `appsettings.Development.json`. No static zone remains.
  `ExportController` is outside the brief's list, but it had to change for `Render(…, calendar)`.
- `StatusResponse.TimeZone` on both sides and in the literals — met. `types.ts`, `wireContract.json`, the descriptor,
  `App.test.tsx`, `ServiceInfo.test.tsx` and `visual/fixtures/shell.ts` all have `America/Los_Angeles`. Targeted
  vitest: 4 files, 99 passed. Mutation (4) is red on both sides.
- The value is in `config-map.yaml`, `appsettings.Development.json` and the factory — met. `appsettings.json`,
  `.Production.json` and the three CronJob manifests have zero diff (`git diff 00e0bb2d --stat -- <those>` is empty).
- Tests that fail on Base — met. The new signatures do not compile at Base. `LocalCalendarTests` (LA 9th, Berlin
  10th), the `SyncWindowTests` Berlin case, and `CalendarComponentTests` (Berlin throttle date plus status `timeZone`,
  unknown/blank/missing id) all exist. Re-run: `Autonomics.Tests` 176/176, `CalendarComponentTests` 6/6.
- `Baselines/ExportMarkdown.md` and the `(America/Los_Angeles)` assertion are unchanged — met: no diff to either, and
  `Autonomics.Tests` is green.
- Docs — met: PROJECT.md §5 uses the brief's wording, API.md has the throttle/export/status lines, GARMIN.md §4 has
  the schedule and window, and `config-map.yaml` has a comment that names the three CronJobs.
- `make visual` green with no baseline change — not re-run (expensive). Accepted on the claim: `git diff --stat`
  shows no PNG.
- `make check` / `make check-task` — main runs `make check-task` after the stamp. Not in my remit.

### Observations
- Mutation (2): `.ValidateOnStart()` has no test of its own. Start fails without it because a hosted service resolves
  the calendar eagerly when a database is configured, and the factory always configures one. The behaviour the brief
  asks for holds. A host with no database (where `SyncShutdownService` is not registered) relies on `ValidateOnStart`
  alone, and no test covers that host. Informational.
- Mutation (3): no component test reaches `SyncService`'s `Plan(…, _calendar, …)` argument with a non-LA zone. The
  unit test proves that `Plan` honours its parameter. Informational.
- The "missing" test checks the key but not the value; the brief requires the value only in general.

### Not reviewed
`make visual` and the full component suite were not re-run (claimed green). The Rancher deploy evidence was not
re-checked.
