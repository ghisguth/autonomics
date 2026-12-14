# M4.13 — falsifier

## Round 1 — b703f173 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made four mutations in the falsify worktree, each restored after, each expected to turn a named test
red; all four did. (1) Generic DELETE 404 title plus renamed 400 `validFrom` error key: expected the two contract
tests red, got exactly `DeleteHrZonesForAnUnknownDateShouldBeNotFoundAsync` and
`DeleteHrZonesWithBadDateShouldBeBadRequestAsync` red (95/97 green, PUT handler untouched). (2) Dropped the
`held.Contains(name)` skip in `RemoveStaleFilesAsync` so every `yyyy-MM-dd.json` file is deleted: expected
over-deletion caught, got `DeletedProfileFileShouldBeRemovedOnSyncAsync` red plus two other sync tests (Rows/Removed
counts and the held file). (3) Removed the `ExecuteUpdateAsync` nulling from the store delete: expected an FK
failure, got both `DeletedProfile*` red on Postgres 23503 `activities_zone_profile_id_fkey`. (4) Removed the
in-request reprocess from the DELETE handler: expected stale zones right after DELETE, got both `DeletedProfile*` red.

### Findings
none

### Done-when
- DELETE route 204 no body / 404 naming the date / 400 ValidationProblem / 503; activities survive null, profile gone
  — met: re-ran Autonomics.ComponentTests with `--filter-class "*SettingsComponentTests"` → 97/0 and
  `--filter-class "*ReprocessComponentTests"` → 24/0; experiments (1), (3), (4) prove the 404 title, the 400 key,
  the FK nulling and the in-request reprocess are each pinned by a test that fails without them.
- Affected range documented in API.md with the POST/PUT rule — met: the DELETE bullet in
  `docs/architecture/API.md` states `from = validFrom`, `to` = next newer minus one day or open, and the manual
  `POST /api/reprocess` rebuild; the reprocess bullet and the route-table row list DELETE; "never deleted" gone.
- db-sync removes the files of deleted profiles; dry run counts; an un-re-synced archive still re-inserts — met:
  `DeletedProfileFileShouldBeRemovedOnSyncAsync` green (re-ran SyncComponentTests → 12/0); DATA.md documents the
  exception, the dry run and the un-re-synced re-insert; experiment (2) proves the held-file guard is tested.
- Red tests at Base, each named with its project — met: all seven named tests exist and are green at HEAD; at Base
  `git grep HttpDelete 8c639e6 -- src/Autonomics/Controllers` is empty so DELETE hits the fallback 404, and the
  seeder Row is 3 cells at Base so the `[1, 0, 1, 1]` assertion fails; the claim cites make check
  "7 new C# tests fail at BASE, 0 waived".
- Existing tests on the path stay green — met: re-ran all five classes (97/90/24/12/3, 0 failed); the golden Row
  updates in `MockSourceComponentTests` and the seeder `SettingsComponentTests` are green in the same runs.
- API.md, DATA-MODEL.md §5, DATA.md updated in the same commits as the behaviour — met: `git show --stat` puts
  API.md + DATA-MODEL.md in 35b39f3 and DATA.md in b703f17, with the code.
- SPA: none — met: no file under `ClientApp/` in `git diff 8c639e6 --stat`; no baseline PNGs; no images added.
- make check then make check-task green — met by claim, gate pending: the claim reports `make check` GREEN after each
  of the three commits; I did not redo the gate (falsifier rule), and `make check-task` runs after this round by
  design.
- Amendment additions — met: `Removed` in `SyncTableResult` and printed, golden stdout updated in the same commit;
  dry run reports the same `Removed` without deleting (test asserts the stale file survives a dry run); stray files
  left alone (name guard + the test's stray assertion); the delete is one Postgres transaction with the
  `ReprocessService` activities lock and `ExecuteUpdateAsync`; `DeleteHrZonesWithBadDateShouldBeBadRequestAsync`
  exists and is pinned (experiment 1); the inventory entry substitutes `2017-01-01` so the same-origin probes reach
  the route (`EndpointInventoryComponentTests.cs:374`).

### Observations
- Done-when #1 words the 404 as "a problem whose detail names the date"; the implementation puts the date in the
  `title`. That matches the PUT precedent (`SettingsController.cs:178`), the brief's own Reuse clause
  (`Problem(title: ..., statusCode:)`), and the existing PUT 404 test which asserts the title; the problem document
  does name the date. Informational, not a defect.
- The 500 title "Profile deleted; the reprocess failed." is pinned by no test — nor is the pre-existing "Profile
  saved; the reprocess failed." (only "Settings saved; the reprocess failed." is, `SettingsComponentTests.cs:878`);
  the mechanism is the shared, tested `ReprocessActivitiesAsync` and the brief requires no DELETE 500 test.
- The store's `LOCK TABLE` line is not individually observable in a request-level test (it would need a concurrency
  test); I verified by reading that the lock string is identical to `ReprocessService.cs:88` (activities scope). The
  implementer disclosed this honestly.
- Experiment (2) turned three sync tests red rather than one: the held-file skip guards every date-named file, so
  removing it also breaks the Rows/Removed assertions of `SyncThenSeedAfterAReplacedProfile` and
  `SyncShouldWriteAFixedPointThatSeedsBackToTheSameFilesAsync`. Detection is robust.

### Not reviewed
- The full suites (ComponentTests 574, Autonomics.Tests 226, Seeder.ComponentTests 84, Seeder.Tests 41) — claimed
  green, not re-run: the five Done-when classes and the seeder classes touched by the stdout change were re-run
  green, and `make check` covers the rest.
- `make check` / `make check-task` gates — not re-run per the falsifier rules; the implementer runs them after this
  round.
- Delete-versus-reprocess concurrency (the point of the table lock) — no test exists or is required by the brief;
  not exercised.
