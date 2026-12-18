# M4.73 — falsifier

## Round 1 — 55dcf7cc (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated `ArchiveLayout.cs:357` (dropped `Directory.Exists(entry) && `) and `ArchiveLayout.cs:361`
(dropped `File.Exists(file) && `) in scratch worktree `falsify-M4.73`; I expected `ArchiveLayoutTests` to fail; both
mutations escaped (33/33 passed). All five brief experiments (a)–(e), `CountSql`, `ArchiveLayout.cs:365`, and
`DayTagTable.cs:80,85,94,100,117` were caught.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Unmutated Done-when tests in `falsify-M4.73` (`ArchiveLayoutTests`, `SettingsComponentTests`, `SyncComponentTests`, `ThrottleComponentTests`) | Done-when 1 | caught: baseline 33/33, 56/56, 20/20, 24/24 green before mutations |
| E2 | Dropped `Directory.Exists(entry) && ` at `ArchiveLayout.cs:357` | fix: ArchiveLayout.cs:357 | escaped: `ArchiveLayoutTests` passed 33/33; a regular file named `settings/day_tags` would throw `IOException` instead of adding a problem |
| E3 | Dropped `File.Exists(file) && ` at `ArchiveLayout.cs:361` | fix: ArchiveLayout.cs:361 | escaped: `ArchiveLayoutTests` passed 33/33; a directory named `settings/day_tags/2026-11-22.json` would be listed in `DayTags` instead of `Problems` |
| E4 | Removed `problems.Add(Display(file));` at `ArchiveLayout.cs:365` (all 3 settings dirs) | fix: ArchiveLayout.cs:365 | caught: `ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings` failed (missing `settings/day_tags/latest.json`, `2026-02-30.json`, `nested`) |
| E5 | Dropped `, new DayTagTable()` at `SeederHostBuilderFactory.cs:40` (brief a) | Done-when 2 | caught: `SeedShouldRestoreTheDayTagsFromTheArchiveAsync` failed (`Sequence contains no matching element` at `SeedRun.Row`) |
| E6 | Dropped staged-not-in-DB `EXISTS` at `DayTagTable.cs:62` (brief b1) | fix: DayTagTable.cs:62 | caught: missing-tag row of `SeedShouldRefuseADayTagsFileWhoseDateTheDatabaseHoldsWithOtherTagsAsync` failed (`ExitCode` 0 instead of 1) |
| E7 | Dropped DB-not-in-staged `EXISTS` at `DayTagTable.cs:63` (brief b2) | fix: DayTagTable.cs:63 | caught: extra-tag row of `SeedShouldRefuseADayTagsFileWhoseDateTheDatabaseHoldsWithOtherTagsAsync` failed (`ExitCode` 0 instead of 1) |
| E8 | Reached via E6/E7: mismatch refusal branch at `DayTagTable.cs:69` | fix: DayTagTable.cs:69 | caught: missing-tag and extra-tag rows both rely on `reader.ReadAsync` returning true to throw `ArchiveInvalidException` |
| E9 | Guarded `DayTagTable.cs:80` (`!= Array`), `:85` (`Length == 0`), `:94` (`!= String`), `:100` (`!seen.Add`), `:117` (`when (ex.SqlState == CheckViolation + "x")`) with false conditions | fix: DayTagTable.cs:80 | caught: `tags: "illness"` failed output check; `tags: []` exited 0; `tags: [5]` failed output check; `["illness","illness"]` exited 0 (`Before 0, Inserted +2, After 1`); `["flu"]` (dry/real + invalid-settings) failed output check (7/35 failed) |
| E10 | Same run as E9 covers `DayTagTable.cs:85` (`GetArrayLength() == 0`) | fix: DayTagTable.cs:85 | caught: `{"tags": []}` exited 0 instead of 1 |
| E11 | Same run as E9 covers `DayTagTable.cs:94` (`ValueKind != String`) | fix: DayTagTable.cs:94 | caught: `{"tags": [5]}` failed `Output.ShouldContain("settings/day_tags/2026-11-20.json")` |
| E12 | Same run as E9 covers `DayTagTable.cs:100` (`!seen.Add(tag)`) | fix: DayTagTable.cs:100 | caught: `{"tags": ["illness", "illness"]}` exited 0 instead of 1 (`stage_day_tags` lacks PK) |
| E13 | Same run as E9 covers `DayTagTable.cs:117` (`when (ex.SqlState == CheckViolation)`) | fix: DayTagTable.cs:117 | caught: `{"tags": ["flu"]}` failed `Output.ShouldContain("settings/day_tags/2026-11-20.json")` in dryRun false, true, and invalid-settings row |
| E14 | Dropped ` ORDER BY tag` in `DayTagSyncTable.cs:28` (brief c) | fix: DayTagSyncTable.cs:28 | caught: `SyncShouldRoundTripDayTagsAsync` failed (`["illness", "alcohol"]` instead of `["alcohol", "illness"]`) |
| E15 | Replaced `ArchiveLayout.TryParseDailyName` with `_ => true` at `DayTagSyncTable.cs:32` (brief d) | fix: DayTagSyncTable.cs:32 | caught: `ClearedDayTagsFileShouldBeRemovedOnSyncAsync` failed (`dry.Row("day_tags")` was `[1, 0, 1, 2]` instead of `[1, 0, 1, 1]`) |
| E16 | Changed `count(DISTINCT date)` to `count(*)` at `DayTagSyncTable.cs:24` | fix: DayTagSyncTable.cs:24 | caught: `SyncShouldRoundTripDayTagsAsync` failed (`sync.Row("day_tags")` was `[3, 2, 0, 0]` instead of `[2, 2, 0, 0]`) |
| E17 | Passed `[]` into `ReadinessThrottle.Evaluate` at `ThrottleService.cs:58` (brief e) | Done-when 4 | caught: `DayTagsWrittenBySqlBeforeGetThrottleShouldExcludeThoseDaysFromTheBaselineAsync` failed (`hrv.baselineCount` was 60 instead of 55) |
| E18 | Checked other paths into silent `day_tags` drop or wrong archive handling: `settings/day_tags` as file (E2), `settings/day_tags/2026-11-22.json` as dir (E3), swapped/missing/extra DB tags (E6, E7), stray file deletion on sync (E15), empty-table wipe guard (`SyncShouldRefuseToRemoveTheWholeDayTagsArchiveWhenTheTableIsEmptyAsync` in E1) | bug class: tools/Autonomics.Seeder/Data/ArchiveLayout.cs:357 | escaped: E2 and E3 survived `ArchiveLayoutTests` (33/33) |
### Findings
1. `ArchiveLayout.cs:357` (`Directory.Exists(entry)`) is untested — dropping it left `ArchiveLayoutTests` green (33/33);
   a regular file at `settings/day_tags` would throw `IOException` instead of recording `"settings/day_tags"` in
   `listing.Problems` —
   `dotnet test --project tools/Autonomics.Seeder.Tests --filter-class '*.ArchiveLayoutTests'` —
   smallest fix: add a test writing a regular file at `settings/day_tags` and asserting `"settings/day_tags"` is in
   `listing.Problems`.
2. `ArchiveLayout.cs:361` (`File.Exists(file)`) is untested — dropping it left `ArchiveLayoutTests` green (33/33); a
   directory at `settings/day_tags/2026-11-22.json` would be listed in `listing.DayTags` instead of
   `listing.Problems` —
   `dotnet test --project tools/Autonomics.Seeder.Tests --filter-class '*.ArchiveLayoutTests'` — smallest fix: add
   `Directory.CreateDirectory(Path.Combine(_root, "settings/day_tags/2026-11-22.json"))` to
   `ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings` and expect `"settings/day_tags/2026-11-22.json"`
   in `listing.Problems`.
### Outside the change
none
### Done-when
- Layout (`ArchiveLayoutTests`) — met: 33/33 passed in `falsify-M4.73`; `DayTagsDirectory`, `DayTagPath`, `DayTags`,
  `DayTagFile`, `TryParseDailyName` reuse, and all three named tests updated.
- Seed (`SettingsComponentTests`) — met: 56/56 passed in `falsify-M4.73`; all new tests, theories, invalid-file rows,
  `AssertNothingWrittenAsync`, and `SyncShouldWriteNoSettingsPathForAnUntouchedDatabaseAsync` assertions present.
- Sync (`SyncComponentTests`) — met: 20/20 passed in `falsify-M4.73`; round-trip exact JSON, cleared-day removal with
  stray `latest.json`, empty-table refusal and `--force-empty-removal`, and existing profile/override tests green.
- Throttle pin (`ThrottleComponentTests`) — met: 24/24 passed in `falsify-M4.73` with `// passes-at-base:` comment on
  existing `ThrottleService` `day_tags` reading.
- Red first — pending: report to cite BASE failure (`make check` claim reports
  `7 new C# tests fail at BASE, 1 waived`).
- Docs (`DATA.md`, `DATA-MODEL.md`, `Makefile`, `SeederUsage.cs`, `SyncCommand.cs`, `ISyncTable.cs`) — met: diff and
  line numbers match the brief; `Later item 4 closed`; no stale `into 7 tables` / `from 7 tables` in `src/`, `tools/`,
  or live docs.
- Falsifier experiments (a)–(e) — met: all 5 reproduced in `falsify-M4.73` and caught (E5, E6, E7, E14, E15, E17).
- `make check` then `make check-task` — pending: `make check-task` runs after GO.
### Observations
- `SeedShouldRefuseAnInvalidSettingsFileNamingItAndWriteNothingAsync` tests `["illness", "illness"]` for exit code 1,
  file name, and `Nothing was written.`, while `DayTagTable.cs:102` also names the duplicate tag `'illness'`; the test
  does not assert the tag name appears in output.
- The `seed` summary table prints `activity_workout_overrides` wider than the 23-char `Table` column (pre-existing from
  M4.72).
### Not reviewed
- Did not check out BASE `e36f869e` in `falsify-M4.73` to independently reproduce the Red-first failures.
- Did not run `make check` or `make check-task` (implementer runs them after GO).

## Round 2 — b720c394 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the two Round 1 escaped mutations in `falsify-M4.73`: dropped `Directory.Exists(entry) && `
at `ArchiveLayout.cs:357` and dropped `File.Exists(file) && ` at `ArchiveLayout.cs:361`. I expected `ArchiveLayoutTests`
to fail on both; line 357 failed `ListShouldReportADayTagsFileAsAProblem` (`DirectoryNotFoundException`), and line 361
failed `ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings` (listed `11/22/2026` in `listing.DayTags`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Unmutated `ArchiveLayoutTests` at `b720c394` in `falsify-M4.73` | Done-when 1 | caught: baseline 34/34 green before mutations |
| E2 | Dropped `Directory.Exists(entry) && ` at `ArchiveLayout.cs:357` (Round 1 E2) | fix: ArchiveLayout.cs:357 | caught: `ListShouldReportADayTagsFileAsAProblem` threw `DirectoryNotFoundException` (33/34, exit 2) |
| E3 | Dropped `File.Exists(file) && ` at `ArchiveLayout.cs:361` (Round 1 E3) | fix: ArchiveLayout.cs:361 | caught: `ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings` failed (`DayTags` included `11/22/2026`, 33/34, exit 2) |
| E4 | Re-checked other paths into silent `day_tags` drop or wrong archive handling: `settings/day_tags` as file (E2), `settings/day_tags/2026-11-22.json` as dir (E3), stray/invalid names (`latest.json`, `2026-02-30.json`, `nested/` in E1) | bug class: tools/Autonomics.Seeder/Data/ArchiveLayout.cs:357 | caught: E2 and E3 both failed `ArchiveLayoutTests` (33/34, exit 2) and E1 verified stray names in `Problems` |
### Findings
none
### Outside the change
none
### Done-when
- Layout (`ArchiveLayoutTests`) — met: 34/34 passed in `falsify-M4.73`; both Round 1 gaps (`ArchiveLayout.cs:357` and
  `:361`) are now caught by `ListShouldReportADayTagsFileAsAProblem` and
  `ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings`; `passes-at-base:` verified against BASE
  `ArchiveLayout.cs` where `settings/day_tags` hit the `else` branch into `problems`.
- Seed (`SettingsComponentTests`) — met: verified in Round 1 (56/56); untouched in `55dcf7cc..b720c394`.
- Sync (`SyncComponentTests`) — met: verified in Round 1 (20/20); untouched in `55dcf7cc..b720c394`.
- Throttle pin (`ThrottleComponentTests`) — met: verified in Round 1 (24/24); untouched in `55dcf7cc..b720c394`.
- Red first — pending: report to cite BASE failure (`make check` reported 8 new C# tests fail at BASE, 1 waived).
- Docs (`DATA.md`, `DATA-MODEL.md`, `Makefile`, `SeederUsage.cs`, `SyncCommand.cs`, `ISyncTable.cs`) — met: verified in
  Round 1; untouched in `55dcf7cc..b720c394`.
- Falsifier experiments (a)–(e) — met: all 5 caught in Round 1 (E5, E6, E7, E14, E15, E17); Round 1 E2/E3 now caught.
- `make check` then `make check-task` — pending: `make check-task` runs after GO.
### Observations
- Round 1's rejection was recorded at `37987242` (`task(M4.73): falsifier NO-GO (tests)`).
### Not reviewed
- Did not re-run `SettingsComponentTests`, `SyncComponentTests`, or `ThrottleComponentTests` (untouched since Round 1).
- Did not run `make check` or `make check-task` (implementer runs them after GO).
