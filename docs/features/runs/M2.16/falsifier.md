# M2.16 — falsifier

## Round 1 — 29972dc (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify`, I changed the guard condition
in all three mock statements in `GarminRawStore.cs` (daily, profile and the activity meta update) from
`<table>.source = 'mock'` to `<table>.source <> 'archive'`. With that change a mock sync can overwrite a `sync` row. I
expected a red component test because the brief says "An archive or sync row is never touched". Instead
`dotnet test src/Autonomics.ComponentTests` passed 264/264. Second, I changed `ActivityFitBlobSyncTable` from
`WHERE source <> 'mock'` to `WHERE source = 'archive'`, which silently drops every `sync`-tagged blob that production
now writes. I expected a red Seeder test. `dotnet test tools/Autonomics.Seeder.ComponentTests` passed 71/71. As a
control, I made the same change to `DailySyncTable`, and
`SeedShouldTreatAnExportedSyncRowAsAFixedPointAsync` went red.

### Findings
1. The mock guard is only half proven. Every mock test seeds `archive` rows, and none seeds a `sync` row. A `sync` row
   can reach a local database through a restored production backup (`make db-restore`), and the guard must leave it
   alone (brief §3: "An archive or sync row is never touched"). The weakened guard above survives —
   `dotnet test src/Autonomics.ComponentTests` with the mutation: `total: 264, failed: 0`. Smallest fix: add one
   `MockSyncComponentTests` case that seeds a `sync` daily row, a `sync` profile row and a `sync` activity with
   edited meta, then asserts each keeps its payload and source after a mock run and that `stored`/`updated` are 0.
2. Nothing proves that `blob-sync` still writes `sync` blobs. Since this task, the production blob store tags new
   zips `sync`. `BlobsSyncShouldSkipMockRowsAsync` seeds only `archive` and `mock` blobs, so a filter that keeps
   `archive` only (and loses every zip the production sync fetched when `make blob-sync TARGET=prod` runs) passes —
   `dotnet test tools/Autonomics.Seeder.ComponentTests` with the mutation: `total: 71, failed: 0`. Smallest fix: add
   a `sync` blob to that test's fixture and assert that it is counted and written.

### Done-when
- Component tests with `Sync:Source = mock` — met: `MockSyncShouldNotOverwriteArchiveRowsAsync`,
  `MockSyncShouldStoreUnseededDaysAsMockAsync`, `MockSyncShouldNotTouchArchiveProfilesAsync` (all 4 kinds, stored 0),
  `MockActivityAndBlobShouldBeTaggedMockAsync` (both real databases), and `MockRunsShouldNotMoveTheSyncCursorAsync`
  (a mock success followed by a sync plan gives the full window 12-03..12-09) are in
  `src/Autonomics.ComponentTests/MockSyncComponentTests.cs`. All are green in my run (264/264 at HEAD).
- Options validator unit test — met: `src/Autonomics.Tests/Sync/SyncSourceOptionsValidatorTests.cs`.
- Seeder tests — met: `MockSourceComponentTests` covers sync/blobs-sync skip (dry and real), seed replacing mock,
  blobs-seed retag, mock-clean, and the dry run. Each needs the new `source` column, so each fails at BASE (but see
  Finding 2).
- `SchemaMappingTests` and the migrations apply/roll back — met: `SchemaMappingTests` was extended and
  `MockSourceMigrationComponentTests` is green.
- `make check` — met: I re-ran it at HEAD, `check: GREEN`. `make check-task` was not run (it is the implementer's
  step after a GO).

### Observations
- The down step of `20261210000100_mock_source.sql` drops `sync_runs.source` without deleting the mock runs first.
  After a rollback, the mock runs would count toward the real cursor (local only, and the brief does not specify it).
- The `mock-clean` target uses `$(LOCK) local-cluster run $@` instead of `$(DATA_LOCK)`. They are the same for
  non-prod.
- Roslyn on macOS ignores `.editorconfig` when a build runs through the `/tmp` symlink. The worktree has to be built
  from `/private/tmp/...` or the analyzer errors are spurious. This affects tooling only, not this task.

### Not reviewed
I did not mutate the profile/activity `db-sync` filters to `= 'archive'` (only the daily one, which is covered). I
did not re-run the Seeder golden output tests or the Autonomics.Tests unit suite.

## Round 2 — 6cbdc9a (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In my worktree at 6cbdc9a I re-applied both Round 1 mutations myself. The first weakens the three
mock guards in `GarminRawStore.cs` to `<> 'archive'`; `dotnet test src/Autonomics.ComponentTests` then fails 1/265,
`MockSyncShouldNotTouchRealSyncRowsAsync`, as expected. The second changes `ActivityFitBlobSyncTable` to
`= 'archive'`; `dotnet test tools/Autonomics.Seeder.ComponentTests` then fails both
`BlobsSyncShouldSkipMockRowsAsync` cases (2/71), as expected. I also tried `= 'archive'` on the profile and activity
db-sync filters. The activity filter goes red through
`SyncShouldRefuseARowWhoseFileWouldNotSeedBackAndWriteNothingAsync`.
The profile filter alone stays green (71/71). I reverted every mutation and the worktree is clean.

### Findings
none blocking.

### Missed earlier
1. Nothing proves that `db-sync` keeps `sync` profile rows. When `ProfileSyncTable` is changed to
   `WHERE source = 'archive'`, `dotnet test tools/Autonomics.Seeder.ComponentTests` still passes 71/71. After real
   syncs, every production profile row is `sync`, so `make db-sync TARGET=prod` would silently leave them out of
   `data/`. The production code is right, so this is class `tests` and §6 does not make it a NO-GO. Smallest fix: add a
   `sync` profile row to `SyncShouldSkipMockRowsAsync` and assert that it is written.

### Done-when
- All items as in Round 1 — met. The two new tests target the Round 1 findings and each goes red under its mutation
  (above). The implementer reports `make check` GREEN at 6cbdc9a. I did not re-run it, because the diff since Round 1
  is tests only.

### Observations
Same as Round 1 (the down step leaves mock `sync_runs`; `$(LOCK)` instead of `$(DATA_LOCK)`).

### Not reviewed
none beyond Round 1's golden or unit re-runs.
