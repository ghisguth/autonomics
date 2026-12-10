# M1.22 — falsifier

## Round 1 — ea6c38f (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktree `/tmp/autonomics/Autonomics/worktrees/falsify` I made three mutations and ran the
five new tests (`dotnet test --project tools/Autonomics.Seeder.ComponentTests` with `--filter-method` on the
SyncRow, KeptSync and FixedPoint names). (a) `SeedSql.Classify` KeptSync filter `NOT NULL AND (kept)` without
`(changed)`; (b) the badge note always empty. I expected both to go red: 5 of 6 failed. Equal sync rows were counted
as kept in the equal test, both dry-run cases and the fixed-point test, and the missing "kept 4 sync row(s)" failed
SeedShouldKeepASyncRow. (c) I removed `{Name}.source <> 'sync' AND` from `RawTable.MergeSql`. I expected the
differing-sync test to go red: it did (1 of 6 failed). Restored: full suite 63/63 green.
### Findings
none
### Done-when
- Classify `keepWhen` with 4 counts; RawTable passes `t.source = 'sync'`; FitIndex/ActivityFitBlob/AppSettings/
  HrZoneProfile pass none (`grep -rn SeedSql.Classify tools/Autonomics.Seeder`) — met; mutation (a) shows it tested.
- MergeSql guard `source <> 'sync'` — met; mutation (c) red; the archive siblings (daily 2026-01-02 sleep, profile
  devices) still update with fetched_at = run instant (asserted).
- SeedTableResult.KeptSync, 6-column Print, badge ", kept N sync row(s)" — met; the badge is asserted and mutation (b)
  was red.
- SeedRun.Row doc and the existing 6-element rows (Seed, BlobsSeed, Settings) — met (diff).
- New tests 1-4 — met (5 test cases, all pass at HEAD).
- DATA-MODEL.md §6 and DATA.md db-seed/blob-seed paragraphs — met (diff: precedence, 6 columns, blob Kept sync
  always 0, db-sync + blob-sync before re-seed).
- make check then make check-task — make check GREEN per the claim (not re-run, per skill); check-task is for the
  implementer after the stamp.
### Observations
- The differing-sync test has an archive sibling only in daily and profile. In garmin_activity_raw both rows are
  `sync`, so no activity row proves that an archive row with a differing `fit_sha256` still updates. The older
  `fit_sha256` test (`[2, 0, 2, 0, 0, 2]`) covers that path.
- The fixed-point test (SyncComponentTests) does not change the sync row's payload, so at Base it would also report
  Unchanged and keep `source`. It fails at Base only because of the column count. It guards against regressions but
  does not prove the precedence rule. That is acceptable as the brief words it.
- `blob-seed` can still replace the `activity_fit_blobs` zip for an activity whose raw row is `sync`. The raw
  `fit_sha256` and the blob sha would then disagree. The brief accepts this and DATA.md documents it (sync before
  re-seed).
- Build note: in a worktree under `/tmp`, `dotnet test` must run from the `/private/tmp/...` real path, otherwise the
  analyzers ignore `.editorconfig`. MTP needs `--filter-method`, not `--filter`.
### Not reviewed
`make check-task` (the implementer runs it); the visual ResultTable alignment at narrow terminal widths.
