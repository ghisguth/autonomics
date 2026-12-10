# M2.20 — falsifier

## Round 1 — 53654f32 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In `falsify-M2.20` I made two changes to `SyncRunner.cs` together: (a) the daily
`PayloadShape.Invalid` case adds the day to `CoveredDays`, so Unparseable counts as covered; (b) I removed
`Responded()` from the profile Unparseable case. Then I ran
`dotnet test --project src/Autonomics.ComponentTests -- --filter-class "*SyncComponentTests"`. I expected
`DayWithOnlyUnparseableAnswersShouldNotCountAsCoveredAsync` and
`ProfileAnswerBetweenOutagesShouldResetTheCountAsync("<not json")` to go red. Result: 67 total, 1 failed, and the one
failure was `ProfileAnswerBetweenOutagesShouldResetTheCountAsync(answer: "<not json")`, so (b) is proven. The
Unparseable test stayed green with (a) applied, so the rule "Unparseable does not count" has no test that can fail.
### Findings
1. **(tests) The Unparseable-not-covered rule has no test that can fail.** Neither does the Done-when rule that
   "`Unparseable` [does] not count". `DayWithOnlyUnparseableAnswersShouldNotCountAsCoveredAsync` makes 2026-12-07
   Unparseable and the older day 2026-12-06 `Unexpected`, then expects `resume_from = 2026-12-06`. `ResumeFrom` scans
   from `window.From` upwards, so 2026-12-06 is the answer whether or not 12-07 counts as covered. I confirmed this with
   mutation (a), and the test stayed green. Smallest fix: make the Unparseable day the oldest uncovered day. For
   example, make only 2026-12-06 Unparseable (every other day answers) and expect `resume_from = 2026-12-06`. Or keep
   two days with the Unparseable one older.
2. **(TASK: Refresh cool-down / docs) One path is not covered, but GARMIN.md says it is.** A forced refresh at the
   open's social-profile `401` that gets a 429 or a block does not cool down. `GarminConnectSession.OpenAsync` (:53-56)
   returns `GarminConnectFailed(Unauthorized, step)`. The session's `Stopped.Refresh` is dropped there, so
   `SyncService` records `"Unauthorized at open"`, `GetLastStopAsync` does not match it, and every "Sync now" reaches
   diauth again. That is the failure mode in the brief's Goal. The new GARMIN.md §4 Cool-down text says "so does a run
   whose forced refresh after a `401` gets that answer". The Stop bullet just above it says the forced refresh covers
   "the social profile call included". So the docs promise a behaviour the code does not have. A real fix needs the
   refresh on `GarminConnectFailed`, which means touching `GarminConnectSession.cs`/`GarminConnectClient.cs`, and the
   brief forbids that. Smallest fix in scope: narrow the GARMIN.md sentence to a refresh during the run (not at the
   open's profile call), and state the open-step gap. The architect decides whether it becomes its own work.
### Done-when
- Outage stop — met. Default 5; the validator and `ValidateOnStart` refuse values below 1 (`SyncRegistrationTests`
  green). The stop goes through `_state.Stop` after `Fail`, so the error is `"<Kind> at <step of the Nth>"`. The count
  runs across phases: the activity phase halts on its first failure, so leaving the reset out there loses nothing. My
  mutation (b) showed the reset tests can fail.
- Cursor rule — met in code; the proof is partial (finding 1). `resume_from` is set only on partial runs, and a
  succeeded run cannot have an uncovered day, because an Unparseable answer or a failure makes the run partial. Failed
  and skipped runs leave it null (`FailedAndSkippedRunsShouldLeaveResumeFromEmptyAsync`). `SyncWindow.Plan` handles a
  set resume the same way even when the run started today. The five new `SyncWindowTests` are green.
- Refresh cool-down — met for an open that answers `GarminConnectUnavailable` and for a mid-run refresh. Not met in the
  docs for the open-step `401` refresh (finding 2). Architect's claim that an open-time cool-down "already works":
  **false**. At BASE, `SyncService` mapped every `GarminConnectUnavailable` to `"Unavailable"` (see the diff's removed
  line), and `GetLastStopAsync` matches only errors that start with `RateLimited` or `Blocked`. The implementer's
  change is needed.
- Named component tests — all 6 are present, and `UnavailableShouldFailAsync` is kept; 66 passed under my mutations,
  with only the expected test failing.
- SyncWindowTests (older than a week, inside the week, clamped, started today, plus the short case) — met: 26/26 green
  across SyncWindow, SchemaMapping and SyncRegistration.
- Store test `RunStoreShouldReturnTheResumeDayOfTheNewestSuccessAsync` — met (SyncStoresComponentTests 7/7 green).
- Architect extra (1), DATA-MODEL.md §7 migration line — met:
  `20261210000200_sync_runs_resume_from.sql adds sync_runs.resume_from (M2.20)`. The §5 column row has been added too.
- Architect extra (2), `SchemaMappingTests` — met: `ResumeFromShouldBeAMappedAndMigratedNullableDate` checks both the
  mapping and the migration as `date null`.
- Docs, GARMIN.md §4 Window, Stop and Cool-down — written; the Cool-down text overclaims (finding 2).
- `make check` then `make check-task` — check-task has not been run yet (it runs after GO).
### Observations
- The `SyncOptionsValidator` summary says "a run that may never fail twice in a row would stop on its first outage".
  That reads oddly: 1 is a valid value and it means stop on the first outage.
- The falsifier worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify-M2.20` still holds mutations (a) and
  (b). Restoring the file was denied by the permission layer, so reset it before the next round.
### Not reviewed
I did not check that the outage threshold is exact (`>=` vs `>`), because the denial above blocked a second mutation.
The implementer's hunk-revert covers it through the request-count assertion in
`ConsecutiveServerErrorsShouldStopTheRunAsync`. I also did not review the fake's `GetActivitiesAsync`, which never
calls `Stop`; that is older code.

## Round 2 — 65784869 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In a fresh worktree `falsify-M2.20-r2` at HEAD, I re-applied mutation (a): the daily
`PayloadShape.Invalid` case adds the day to `CoveredDays`. Then I ran all 67 `SyncComponentTests`. I expected
`DayWithOnlyUnparseableAnswersShouldNotCountAsCoveredAsync` to go red. It did, and it was the only failure (66 passed).
The test from d031a21 can now fail.
### Findings
none
### Done-when
- Finding 1 (Unparseable-not-covered proof) — fixed. d031a21 makes the oldest day (2026-12-03) Unparseable and
  expects `resume_from = 2026-12-03`; mutation (a) turns it red.
- Finding 2 (cool-down docs) — fixed. In 459a4f4, the GARMIN.md §4 Cool-down text now covers only a forced refresh
  during the run. It names the opening social-profile `401` → `429`/block path as a known gap: it records
  `Unauthorized at open` and starts no cool-down. That now matches the code, and the gap is reported, not hidden. The
  brief keeps `GarminConnectSession.cs` out of scope, so the gap is not a NO-GO for this task.
- Outage threshold (`>=` vs `>`) — checked by reading the tests, not by mutation (see Not reviewed).
  - `ConsecutiveServerErrorsShouldStopTheRunAsync` asserts exactly 5 daily requests, the last one being `All[4]`, the
    error at `All[4]`, and `failures = 5`.
  - `OutageStopShouldFollowTheConfiguredLimitAsync` asserts exactly 2 daily requests with a limit of 2.
  - With `>` each run would send one more call, so both would fail.
- The other items are as in round 1. 459a4f4 also corrects the validator summary (Observation 1, round 1).
### Observations
- My round-1 worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify-M2.20` still holds the round-1
  mutations. Round 2 used `/private/tmp/autonomics/Autonomics/worktrees/falsify-M2.20-r2`, which holds mutation (a).
  Both are throwaway; I did not force-remove either.
### Not reviewed
- I did not run the `>=` → `>` mutation. In round 1 the permission layer denied this change twice, and I did not try
  it again in another form. The exact-count assertions quoted above pin the threshold instead.
