# M2.18 — falsifier

## Round 1 — c98cf21b (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In a throwaway worktree at c98cf21 I made five
mutations, one at a time, each followed by a run of `MockSourceComponentTests` (14 tests, all green before any
mutation). None of them repeats the implementer's undo experiment.
(A) In `SeedSql.Classify` I dropped `AND NOT ({replaceWhen})` from Unchanged, so the four counts no longer sum to the
staged rows. I expected the fixed-point test to go red. It did, and so did `BlobsSeedShouldRetagAnEqualBytesMockBlob`.
(B) I removed the `"t.source = 'mock'"` replace argument from the blob classify, keeping the merge. I expected the
equal-bytes mock blob to be counted Unchanged. `BlobsSeedShouldRetagAnEqualBytesMockBlob` went red.
(C) I removed `t.source <> 'sync' AND` from the blob merge, keeping the classify. the keep-a-sync-blob test
went red because the bytes were overwritten.
(D) I widened the migration down to `DELETE FROM activities;`. `MigrationDown…` went red because the archive
activity 1 was deleted, so the "archive untouched" check holds.
(E) I widened mock-clean's activities filter to `true`. Both `MockCleanShouldDeleteProjectedMockActivitiesFirst`
cases went red.
After each run I restored the tree with `git checkout`. The full Seeder component suite then ran 81 tests with 0
failures.
### Findings
none
### Done-when
- Red tests in MockSourceComponentTests.cs: mock-clean with projected activities and strength_sets (wet and dry run),
  sync blob with different bytes (Kept, bytes and source kept), sync blob with equal bytes (Unchanged, stays `sync`).
  Met: the tests exist. Mutations C and E turn them red, and the suite is green at HEAD.
- Migration down deletes dependent rows first. Met by a component test that runs the down text against a fully
  migrated database (no dbmate here). Mutation D shows the test checks the archive rows as well as the mock ones.
- `make -n mock-clean BASE_URL=https://localhost:5201/autonomics` gives a curl to the dev server's
  reprocess route. Without the variable it gives the default `https://localhost/autonomics/api/reprocess`. `make help`
  shows the BASE_URL line. Met.
- Stdout and exit codes: the only change is that the Kept and Updated counts move as the claim says. The header is
  already `Kept` (`SeedCommand.cs:202`). mock-clean's table gains an `activities` row (`run.Row("activities")` is
  asserted). There is no golden-output change, and none is needed. Met.
- Amendment item 4: the equal-payload mock `garmin_daily_raw` row is Updated and retagged `archive`, and the second
  run counts it Unchanged (`[3,0,1,0,2,3]` then `[3,0,0,0,3,3]`). Mutation A proves the fixed-point assertion bites.
  The other `Classify` callers default `replaceWhen` to `"false"`, so they are unchanged (81 green). Met.
- Amendment item 5: the down section deletes mock sync_runs before dropping the column. The test asserts 2 remaining
  runs and that the column is gone. Met.
- Scope: the code diff touches only the files in the brief's Scope. `docs/features/briefs/M1.44.md` and
  `registry.yaml` in the range come from other tasks' registry commits. The up section of the migration is
  untouched. Met.
### Observations
- `ActivityFitBlobSeedTable` does not override `KeptReason`, so a kept sync blob prints the default
  `activity_fit_blobs: 1 row(s) kept`. A raw table prints `1 sync row kept`, with the count formatted.
  Informational only.
- The rollback proof runs the down text with Npgsql rather than dbmate. The brief allows a component test. The test
  is new rather than an existing one, and the report should say so.
### Not reviewed
I did not test a real dbmate rollback, because dbmate is not installed here.
