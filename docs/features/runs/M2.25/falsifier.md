# M2.25 — falsifier

## Round 1 — 36f4d373 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I tried to undo each production hunk in my worktree (`worktrees/falsify-M2.25`) and run the matching
test: the Classify outage branch, `Outage` in the stop condition, `Outage` in the exchange arm, the `cf-mitigated`
guard, the `>= 500` threshold, the `BodyKind.Html` guard, `OutageError` in `GetLastStopAsync` and in `StartsCoolDown`,
and `Outage` in `FakeGarminConnectSession.Stop`. The permission system denied the mutation step, so no hunk was undone
and no test was seen to go red. I ran the new tests unchanged at HEAD instead: all green (below). That is a green
output read, not an experiment, so CODE cannot be GO on this round.

### Findings
1. No mutation experiment ran (permission denied for the mutation script in my scratch worktree); the red-first claim
   is the implementer's alone and unverified by me. This is a procedural block, not a code defect found: reading the
   diff I found no wrong behaviour. Smallest fix: the user allows the mutation step (edits in
   `/private/tmp/autonomics/Autonomics/worktrees/falsify-M2.25` plus `git checkout -- src` there), then a resumed
   round re-runs the hunk-undo list above.

### Done-when
- Classify returns `Outage` for >= 500, Html, no `cf-mitigated`, before `GarminResponse.Failure`; stop includes
  `Outage` — met by reading (`GarminConnectSession.cs` lines 178-182, 296); theory rows 500/502/503 pass.
- Exchange maps `Outage` to `StepOutcome.Unexpected` — met by reading (line 29); `FailureStep` is read on every
  failure path (session lines 56, 108, 132, 256), so the theory would throw without the arm.
- `SyncRunStore.OutageError` and `GetLastStopAsync` match — met (lines 29, 168), plus `StartsCoolDown` (line 240).
- Garmin.Tests theory and cf-mitigated fact, 403 stays Blocked — met:
  `dotnet test --project src/Autonomics.Garmin.Tests --filter-class "*GarminConnectClientTests"` 79/79 passed.
- `SyncComponentTests.CoolDownShouldSkipAfterAnOutageAsync` and `SyncStoresComponentTests` stop row — met: the
  component filter for both plus the rate-limit sibling, 3/3 passed. Red on BASE not re-verified (see Findings).
- GARMIN.md kind list, stop, cool-down name `Outage` and the outage-stop distinction — met (diff lines 196, 252-256,
  272-279).
- `git grep -n "Blocked" -- deploy docs` — met: only `API.md:58` (auth outcome table, out of scope) and GARMIN.md; no
  alert or runbook.
- `make check`, `make check-task` — not mine to run; implementer reports `make check` green.

### Observations
- SPA `syncError.ts` and its test are outside the brief's Touch list (the brief forbids the SPA); the claim says the
  orchestrator asked for it to keep `describeSyncError` in step. vitest `syncError.test.ts` 23/23 passed. Small,
  consistent, no baseline change.
- `GarminFetchFailure.Blocked` doc now says "on a 4xx", but a `cf-mitigated` answer on any status (200, 5xx) is still
  `Blocked`; the comment is narrower than the behaviour.

### Not reviewed
- All mutation experiments (permission denied). Full suites and `make visual` left to `make check-task`.

## Round 2 — f9d8065e (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I ran no mutation of my own this round either: round 1's mutation step was denied by the permission
system, and I did not retry it or work around it. I checked out f9d8065e in my worktree (no tracked edit) and re-ran
`GarminConnectClientTests`: 79/79 passed. The implementer reports a hunk-undo run of its own in
`worktrees/undo-M2.25` (removed since), with all nine mutations RED. I cannot check that report, and the skill does not
let a green output or the implementer's own report stand in for my experiment.

### Findings
1. Round 1 finding 1 still holds: I have run no experiment. Nothing I read is wrong. The implementer's mutation list
   matches the hunks I would have undone, and each one is plausibly covered: the theory asserts the kind, `Stopped`
   and one request; the cf-mitigated fact; the two component tests assert the `CoolingDown` skip and `CoolDownUntil`.
   Smallest fix, which is the user's decision: allow mutation edits in
   `/private/tmp/autonomics/Autonomics/worktrees/falsify-M2.25` so I can run a round 3, or have the user accept the
   implementer's experiment in place of mine.

### Done-when
- Unchanged from round 1, all met except `make check-task` (the implementer runs it). The new commit f9d8065e touches
  only a doc comment (`GarminFetchFailure.cs`, `Blocked` summary), and Garmin.Tests are still green at f9d8065e.

### Observations
- Round 1's `Blocked` doc-comment observation is fixed by f9d8065e.

### Not reviewed
- Mutation experiments (permission denied). Component tests not re-run at f9d8065e (comment-only change since 36f4d373).

## Round 3 — f9d8065e (re-check of round 2, own mutation experiment)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M2.25` at f9d8065e, I undid nine production hunks one at a time with the Edit
tool, ran the matching test, and restored that file with `git restore` before the next hunk. All nine went red; the
tree is clean at the end. Garmin hunks used `--filter-class "*GarminConnectClientTests"`. Store and fake hunks used
the two Outage component tests.
1. Classify branch disabled (`&& response.Status < 0`): the theory rows 500, 502 and 503 failed (3 of 79).
2. `Outage` dropped from the stop condition: the same 3 rows failed (`Stopped` and the request count).
3. `Outage` dropped from the exchange arm: the build failed with `IDE0072` (Populate switch). The analyzer catches the
   brief's `_ => throw` trap at build time, before any test runs.
4. `CfMitigated is null` guard dropped: `AnHtmlServerErrorWithACloudflareMitigationHeaderShouldStayBlockedAsync`
   failed (1 of 79).
5. Threshold `>= 500` changed to `>= 400`: both 403 rows failed (2 of 79).
6. `BodyKind.Html` guard dropped: 6 tests on the JSON 5xx `ServerError` path failed.
7. `OutageError` dropped from `GetLastStopAsync`: `AnOutageStopShouldCountAsAStopAsync` and
   `CoolDownShouldSkipAfterAnOutageAsync` failed.
8. `OutageError` dropped from `StartsCoolDown`: `AnOutageStopShouldCountAsAStopAsync` failed on `CoolDownUntil`.
9. `Outage` dropped from the string arm of `FakeGarminConnectSession.Stop`: `CoolDownShouldSkipAfterAnOutageAsync`
   failed.

### Findings
none. Round 1 and round 2 finding 1 (no experiment of mine) is resolved by the experiment above.

### Done-when
- Unchanged from round 1. Every item is met except `make check-task`, which the implementer runs next.

### Observations
- The runtime `_ => throw` arm in `GarminConnectExchange.Outcome` cannot be reached by a missing member, because
  `IDE0072` fails the build first. The brief's "compiles and throws at runtime" trap does not hold in this repo.
- Hunk 9 only mutated the `string` arm. The `byte[]` arm of the fake is not covered by an Outage test (download path).
  It is a test double, so this is informational.

### Not reviewed
- Full suites, `make visual` and `make check-task` are left to the implementer.
