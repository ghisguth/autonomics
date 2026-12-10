# M1.31 — falsifier

## Round 1 — 69e34c14 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I did two mutations of `AppSettingsTable.cs` in my worktree. (1) I removed the merge's new
`AND (app_settings.updated_at IS NULL OR app_settings.updated_at < excluded.updated_at)` guard, expecting the
newer-database and equal-instant cases to be overwritten: both non-dry-run cases of
`SeedShouldKeepSettingsTheDatabaseSavedAtOrAfterTheFileAsync` went red on the stored `targets` (2 failed, 26 passed).
(2) I put the guard back and changed the classifier's `t.updated_at >= s.updated_at` to `>`, expecting the equal-instant
case to be misclassified and written: that case went red (1 failed, 27 passed). Reverted: the full suite has 75 passed
and 0 failed.
### Findings
none
### Done-when
- Red test first, newer database row kept, counted under Kept, reason printed — met: the new theory asserts the row
  `[1, 0, 0, 1, 0, 1]`, `app_settings: database is newer` and the untouched `targets`. Mutation (1) makes it fail.
- Null or older database `updated_at` still updated — met: `SeedShouldUpdateSettingsTheDatabaseSavedBeforeTheFileAsync`
  (older) and `SeedShouldRestoreTheSettings…` (default row, null `updated_at`) give Updated 1.
  Equal instant with different sections keeps the database row — met (theory case 2, mutation (2) shows the test can
  fail).
  Equal sections and equal instant stay Unchanged — met (the `again` run of the restore test gives `[1,0,0,0,1,1]`).
  Dry run gives the same counts and reason without writing — met (theory case 3).
  The file's `updated_at` can never be null (StageAsync refuses that), so the classifier and the merge cannot disagree
  on a null instant.
- `Kept sync` becomes `Kept` for every table, reasons printed under the table, Seed/Blobs tests updated — met
  (`SeedCommand.cs` Print and the Info lines; `grep -rn "Kept sync"` in code shows only `ShouldNotContain` asserts).
  The report's Behaviour changes are still to be written by the implementer.
- `DATA.md` states the rule — met (the settings paragraph and the db-seed/blob-seed paragraphs).
- `make check` / `check-task` / report / end-task — not mine to run; I re-ran
  `dotnet test --project tools/Autonomics.Seeder.ComponentTests`, which gave 75 passed and 0 failed.
### Observations
- The diff also touches `ISeedTable.cs`, `RawTable.cs`, `SeedTableResult.cs` and `SeedRun.cs`, which the Scope's Touch
  list does not name. Each one is needed for the per-table reason line and the `KeptSync` to `Kept` rename that the
  Done-when asks for, so this is not a NO-GO.
- When the two `updated_at` values are equal and the sections differ, the tool prints "database is newer" although the
  database is the same age as the file. The brief uses this exact wording, so it is informational only.
- The final line changes from `kept N sync row(s)` to `kept N row(s)`. The claim states this, so the report should
  list it under Behaviour changes.
### Not reviewed
- I did not reproduce the failures at BASE. The two mutations show that the new tests fail without the fix.
