# M4.16 — falsifier

## Round 1 — 0d8eb3ef (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made four mutations in my worktree, one at a time, each restored before the next. (1) I removed
`ON CONFLICT (activity_id) DO NOTHING` from the store's INSERT. I expected the keep-first and race tests to go red.
`AddAsyncShouldKeepTheFirstBlobAsync` and `AddAsyncShouldReturnTheStoredHashWhenAnotherWriterInsertedFirstAsync` both
failed with 23505 on `activity_fit_blobs_pkey` (2 of 3 failed). (2) I made the store return the argument's hash
instead of re-reading the row. Both tests failed on `again` and `returned` (2 of 3). (3) I changed the migration's
up to `CREATE UNIQUE INDEX`. `UpShouldAllowTwoRowsWithOneHashAndKeepAPlainIndexAsync` and
`AddAsyncShouldStoreTwoActivitiesWithIdenticalBytesAsync` failed with 23505 on `activity_fit_blobs_sha256_idx`.
Separately I changed the down to a plain index, and `DownShouldRestoreTheUniqueIndexAsync` failed. (4) I put a
`seen` HashSet duplicate-bytes refusal back into `ActivityFitBlobSeedTable.StageAsync`.
`BlobsSeedShouldLoadTwoZipsWithIdenticalBytesAsync` failed (exit 1, 8.zip refused); the other 6 blob-seed tests
passed. Unmutated HEAD: ComponentTests 496/496 and SchemaMappingTests 6/6 pass.
### Findings
none
### Done-when
- Migration `20261212000000_blob_sha256_plain_index.sql` — met: the up section drops the index and creates a plain
  one; the down section restores the unique index, with the "fails loudly" comment; mutations (3) went red.
- `AddAsync` INSERT ... ON CONFLICT then re-read, with no read first — met: it uses `ExecuteSqlAsync` with an
  interpolated string, `created_at` from `TimeProvider` and `source` as before, and returns the stored hash
  (mutations 1 and 2 went red). The interface doc comment is unchanged and still true.
- Store component tests on the real blob database — met: there are three tests in
  ActivityFitBlobStoreComponentTests.cs, and the interceptor fires on the first command that starts with INSERT, on
  both reader and non-query, as the Amendment asks. Its competing insert is checked (1 row affected), and the test
  asserts `Fired`, the winner's hash and a row count of 1.
- Migration test — met: BlobSha256IndexMigrationComponentTests checks up (two rows share a hash, no UNIQUE in
  `indexdef`) and down (UNIQUE again, and a second row with the same hash throws).
- Seeder: offender logic removed, test updated and added, DATA.md and class summary updated — met; see mutation (4).
  The diff shows the refusal wording and the exit-code change (1 to 0) for this input; the claim reports them as
  deliberate.
- DATA-MODEL.md sha256 row — met ("plain index, two activities may share bytes").
- No in-memory blob store in the sync tests — met: SyncHarness passes `CreateBlobDatabaseAsync()`.
  BlobStoreShouldKeepTheFirstBlobAsync moved to the real database. MockSyncComponentTests already used a real blob
  database, and SyncComponentTests goes through the harness. 496/496 green.
- SchemaMappingTests green — met: 6/6.
- `make check` / `make check-task` — check-task is the implementer's next step; not run by me.
### Observations
No test pins blob `created_at` to the injected `TimeProvider`: nothing asserts `created_at` for a row the store
writes, so `DateTimeOffset.UtcNow` would pass. This gap was already there at BASE and the brief does not ask for such
a test. Informational only.
### Not reviewed
I did not run the race test in a BASE worktree myself. Mutation (1) shows that the same test raises 23505 against a
plain INSERT, and the implementer reports the BASE run. I did not re-run `make check`.

## Round 2 — f50f20b4 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I moved my worktree to f50f20b4 and checked that the code diff since 0d8eb3e is only the added
comment line. Then I put the BASE `AddAsync` back into `ActivityFitBlobStore.cs` (read first, `Add` +
`SaveChangesAsync`) and ran ActivityFitBlobStoreComponentTests. I expected the waived keep-first test to pass and the
race test to fail. `AddAsyncShouldKeepTheFirstBlobAsync` passed against the BASE store, so the waiver is honest.
`AddAsyncShouldReturnTheStoredHashWhenAnotherWriterInsertedFirstAsync` failed with a DbUpdateException (23505 on
`activity_fit_blobs_pkey`); that is the BASE run round 1 left unreviewed.
`AddAsyncShouldStoreTwoActivitiesWithIdenticalBytesAsync` passed here because the migration is present;
round 1's mutation (3) already shows it red without it. I restored the file afterwards and the worktree is clean.
### Findings
none
### Done-when
- Unchanged since round 1: all items met. The only new line is a test comment that changes no behaviour.
- `make check-task` — the implementer's step; the tests-fail-at-base waiver for the keep-first test is justified,
  since it pins behaviour that already existed and moved from the in-memory test.
### Observations
none new (the `created_at` gap from round 1 stands, informational)
### Not reviewed
none
