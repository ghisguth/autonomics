# M5.24 — falsifier

## Round 1 — 5a255baa (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran all seven of the brief's falsifier experiments as mutations in
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M5.24` (created from HEAD 5a255baa); I expected each
to turn its named test red; all seven did, with the exact symptoms the claim names (cursor window
12-08..12-09, 31-day window, ActivitiesAdded 1 ≠ 2, Partial ≠ Failed, a `profile ` request, window
11-05..12-04, resume_from 2026-11-20). One probe beyond the list — dropping `&& !knownIds.Contains(...)`
in the backfill walk — did NOT turn `BackfillShouldTakeOnlyUnknownActivitiesInsideTheWindowAsync` red:
the seeded blob makes `GetSha256Async` skip the download and `InsertActivityAsync` is
`ON CONFLICT DO NOTHING`, so a known id is neither re-downloaded nor recounted in any reachable state;
the walk filter is defence in depth and the mutation is behaviourally equivalent there, not an escaped
defect.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `&& e.Trigger != backfill` in `GetLastSuccessAsync` (brief (a)) | fix: SyncRunStore.cs:137 | caught: `BackfillShouldNotMoveTheScheduledCursorAsync` red — the scheduled window became 2026-12-08..2026-12-09, the backfill row moved the cursor |
| E2 | `1 - ChunkDays` → `-ChunkDays` in `BackfillWindow.Plan` (brief (b)) | fix: BackfillWindow.cs:57 | caught: `BackfillWindowTests` 1/8 red and `BackfillShouldWalkThirtyDaysBelowTheOldestStoredDayAsync` red (31-day window) |
| E3 | Removed the backfill `continue` in `StoreNewAsync` (brief (c)) | fix: SyncRunner.cs:317 | caught: `BackfillShouldGoOnAfterAFailedDownloadAndAFailedDayAsync` red — the failed download halted the phase, ActivitiesAdded 1 ≠ 2 |
| E4 | Dropped `_state.Stop ??= _state.Failures[^1]` in `RunBackfillActivitiesAsync` (brief (d)) | fix: SyncRunner.cs:222 | caught: `BackfillShouldStopOnAFailedActivityPageAsync` red — the failed page no longer stopped the run |
| E5 | Dropped `&& !_backfill` from the profiles condition in `RunAsync` (brief (e)) | fix: SyncRunner.cs:73 | caught: `BackfillShouldWalkThirtyDaysBelowTheOldestStoredDayAsync` red — a `profile ` request appeared in a backfill |
| E6 | Dropped the `FailedWindowTo` branch of `Frontier` (brief (f)) | fix: BackfillWindow.cs:32 | caught: `FrontierShouldRetryTheWindowOfAFailedBackfill` red (unit 1/8) and `BackfillRateLimitShouldCoolDownEveryTriggerAndRetryTheWindowAsync` red |
| E7 | Removed `backfill ? null :` in `Finish` (brief (g)); the bare removal fails IDE0060, so the `backfill` parameter and its call-site argument went too | fix: SyncService.cs:107 | caught: `BackfillShouldGoOnAfterAFailedDownloadAndAFailedDayAsync` red — `resume_from` was 2026-11-20, not NULL |
| E8 | Dropped `&& !knownIds.Contains(listed.Meta.ActivityId)` in `RunBackfillActivitiesAsync` | fix: SyncRunner.cs:250 | equivalent: `BackfillShouldTakeOnlyUnknownActivitiesInsideTheWindowAsync` still passed — the seeded blob skips the download and `InsertActivityAsync` is `ON CONFLICT DO NOTHING` (GarminRawStore.cs:37), so no reachable state changes |
### Findings
none
### Outside the change
none
### Done-when
- 1 Migration — met: `db/migrations/20261214000200_sync_runs_backfill_trigger.sql` matches the snippet
  (version free: `20261214000100` is the previous one); PostgresFixture applied it in every component run.
- 2 Wire — met: `SyncTrigger.Backfill` after `CatchUp`, `SyncBackfillRequest`, `WireValues` entry,
  `types.ts`, `wireContract.json`, `wireContract.test.ts` all as the brief writes them;
  `WireContractShouldMatchTheModels` 1/1 and vitest `wireContract.test.ts` 74/74 re-run by me.
- 3 Storage — met: `GetOldestDailyDateAsync` (Min twin), `BackfillProgress`, `GetBackfillProgressAsync`,
  the cursor filter and the interface summary all as written; exercised by the component tests
  (E1 proves the cursor filter).
- 4 Planner — met: `BackfillWindow.cs` matches the snippet plus the analyzer-required tags;
  `BackfillWindowTests` 8/8 re-run.
- 5 Service — met: `StartCoreAsync` split, the `Refused` check before the `Skipped` check, `Prelude`
  fifth member, the `PrepareAsync` backfill block after `AbandonRunningAsync`, the window selection and
  the `backfill ? null :` resume all match.
- 6 Runner — met: ctor `_backfill`, profiles guard, walk dispatch, the `continue` branch,
  `RunBackfillActivitiesAsync` all match; E3–E5 prove the guards.
- 7 Route — met: `BackfillAsync` matches the snippet verbatim; `SyncNowComponentTests` 8/8 and
  `EndpointInventoryComponentTests` 105/105 re-run.
- 8 Make and docs — met: `garmin-backfill` target and `.PHONY` as written; README, GARMIN.md (Backfill
  bullet, Activities wording), API.md (row + JSON rule), DATA-MODEL.md (three lines) all match.
- Tests — met: `BackfillWindowTests` 8/8, `SyncBackfillComponentTests` 8/8, `SyncNowComponentTests` 8/8,
  `EndpointInventoryComponentTests` 105/105, `Autonomics.Tests` full 253/253, vitest 74/74 — all re-run
  by me at HEAD; the failing example
  `--filter-method '*BackfillShouldWalkThirtyDaysBelowTheOldestStoredDayAsync'` passes; red-at-base logs
  show the claimed CS0117/CS1061/CS0103 errors (11 CS errors in the component log).
- Falsifier experiments (a)–(g) — met: all seven re-run as mutations in my own worktree, each turned
  its named test red (E1–E7 above).
- Visual baselines — met: `git diff ace5a465..HEAD --stat` holds no PNG under `ClientApp/visual`.
- `make check` then `make check-task` green — met for `make check` by the claim (GREEN at every commit)
  plus my re-run of every suite it builds at HEAD; `make check-task` is the gate after this verdict
  (the falsifier never runs it).
### Observations
- The migration file ends without a trailing newline while every sibling migration ends with one; no
  analyzer covers SQL, so `make check` does not flag it. Cosmetic.
- E8: the brief's `TakeOnlyUnknownActivities` test cannot distinguish the walk's `knownIds` filter from
  `StoreNewAsync`'s own dedup (blob-exists skip + `ON CONFLICT DO NOTHING`). The filter is present and
  correct; the brief's test plan prescribes this exact fixture, so this is a note on the plan, not a
  gap in the implementation.
- The red-at-base logs also carry SA1518/IDE0005 errors from an intermediate state (test files before
  their final fixup); the claimed compile errors are present alongside them.
### Not reviewed
- `make check` history over the seven commits (only HEAD's suites re-run); the deployed-app `curl`
  example (needs a deployment; the in-process route tests cover the same controller path, as the claim
  states).
