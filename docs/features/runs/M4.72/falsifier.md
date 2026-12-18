# M4.72 — falsifier

## Round 1 — 887541a2 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I ran the brief's (a)-(d) and sixteen more mutations in the falsify worktree; I expected the key
seed, sync and layout lines to turn their named tests red; all did, except two guards — the `updated_at` TryParse
branch and the mock rule in the held-file SQL — which no test can see.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Factory seed list minus `ActivityWorkoutOverrideTable` (brief (a)) | Done-when 2 | caught: `SeedShouldRestoreTheWorkoutTypeOverridesFromTheArchiveAsync` failed 1, succeeded 0 |
| E2 | Factory sync list minus `ActivityWorkoutOverrideSyncTable` | fix: SeederHostBuilderFactory.cs:52 | caught: `SyncShouldRoundTripAWorkoutTypeOverrideAsync` failed 1 |
| E3 | `SyncCommand.cs:140` predicate also required `TryParseDailyName` (brief (b); the bare swap is unbuildable, IDE0060) | fix: SyncCommand.cs:140 | caught: `DeletedOverrideFileShouldBeRemovedOnSyncAsync` failed 1 |
| E4 | `RowsSql` dropped `AT TIME ZONE 'UTC'` (brief (c)) | fix: ActivityWorkoutOverrideSyncTable.cs:31 | caught: Tokyo test `SyncShouldWriteTheSameBytesUnderANonUtcSessionTimeZoneAsync` failed 1 |
| E5 | `ActivityProjection.cs:207` passed null instead of the override (brief (d)) | fix: ActivityProjection.cs:207 | caught: `WorkoutTypeOverrideWrittenBeforeTheFirstReprocessShouldBeAppliedAsync` failed 1 |
| E6 | `ListSettings` overrides branch: `Directory.Exists` to `File.Exists` | fix: ArchiveLayout.cs:333 | caught: `ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings` failed 1 |
| E7 | `MergeSql` dropped the `updated_at <` guard | fix: ActivityWorkoutOverrideTable.cs:45 | caught: `SeedShouldKeepAnOverrideTheDatabaseSavedAtOrAfterTheFileAsync` failed 1 |
| E8 | Guard dropped the `InstantWithOffset` regex condition | fix: ActivityWorkoutOverrideTable.cs:68-70 | caught: invalid-settings theory failed 1 of 23, the no-offset row |
| E8b | Guard dropped the `TryParse` condition (regex kept); ran all SettingsComponentTests | fix: ActivityWorkoutOverrideTable.cs:69-70 | escaped: 39/39 green; no test feeds an `updated_at` that passes the regex but is not a real date |
| E9b | `HeldFileNamesSql` dropped `WHERE {NotMock}`; ran the mock and both deletion tests | fix: ActivityWorkoutOverrideSyncTable.cs:35 | escaped: the mock test stayed green; no test has a file on disk for a mock-only override |
| E10 | `HrZoneProfileSyncTable` `RemovableName` swapped to override names | fix: HrZoneProfileSyncTable.cs:30 | caught: `DeletedProfileFileShouldBeRemovedOnSyncAsync` failed 1 (batch: 1 failed, 2 succeeded) |
| E13 | Inner `if` neutered: every file an override with id 0, none reported a problem | fix: ArchiveLayout.cs:337-342 | caught: `ListShouldFindTheSettingsFilesAndReportEveryOtherNameUnderSettings` failed 1 |
| E14 | `.json` suffix strip dropped from `TryParseActivityOverrideName` | fix: ArchiveLayout.cs:102 | caught: `OverrideNamesShouldParseTheCanonicalIdOnly` failed 2, succeeded 5 |
| E15 | `RemovableName` lambda swapped to `TryParseDailyName` | fix: ActivityWorkoutOverrideSyncTable.cs:35 | caught: `DeletedOverrideFileShouldBeRemovedOnSyncAsync` failed 1 |
| E16 | `workout_type` non-string check removed | fix: ActivityWorkoutOverrideTable.cs:76 | caught: invalid-settings theory failed 2 of 23 with E17: the `workout_type: 5` and `bogus` rows |
| E17 | `catch` filter dead (`&& false`; CA1823 forces keeping the constant) | fix: ActivityWorkoutOverrideTable.cs:89 | caught: same run as E16, the `bogus` row went red |
| E18 | Defect class: user input silently dropped by seed or sync. Other paths into it in the changed code: a bad file must be named not dropped (E16, E17), a newer db row kept (E7), a reset not resurrected (E3, E15), the session zone not leaked (E4) | bug class: tools/Autonomics.Seeder/Seeding/ActivityWorkoutOverrideTable.cs | caught: each path named has a caught row above |

### Findings
1. `ActivityWorkoutOverrideTable.cs:69-70`: the `updated_at` TryParse branch has no test. A file whose `updated_at`
   passes the regex but is not a real date (`2026-02-30T00:00:00Z`) is refused by the code but nothing pins it; with
   the condition neutered (E8b) all 39 SettingsComponentTests stay green and the file stages `DateTimeOffset.MinValue`.
   — `dotnet test tools/Autonomics.Seeder.ComponentTests --filter-class '*.SettingsComponentTests'` (E8b) stays green.
   — smallest fix: one more InlineData row in `SeedShouldRefuseAnInvalidSettingsFileNamingItAndWriteNothingAsync`,
   `settings/activity_workout_overrides/42.json` with
   `{"updated_at": "2026-02-30T00:00:00Z", "workout_type": "threshold"}`.
2. `ActivityWorkoutOverrideSyncTable.cs:35`: the brief's decision that a mock-only override is skipped "in its count,
   rows and held-file SQL alike" is unproven on the held-file side (E9b): dropping the rule there keeps every test
   green, because no test puts a file on disk for an override that is (or becomes) mock-only.
   — `dotnet test tools/Autonomics.Seeder.ComponentTests --filter-class '*.SyncComponentTests'` (E9b) stays green.
   — smallest fix: extend `SyncShouldNotWriteAnOverrideWhoseActivityTheDatabaseHoldsOnlyAsMockAsync`: sync once with
   both activities real (files written), mark 42 mock, sync again; assert `42.json` removed and `43.json` kept.

### Outside the change
none

### Done-when
- Layout — met: ArchiveLayoutTests 33/33 green re-run at HEAD; E6, E13, E14 each turn their named test red.
- Seed — met: SettingsComponentTests 39/39 green re-run; E1, E7, E8 catch the key lines. Finding 1 is a proof gap
  beside the named clauses, not an unmet clause.
- Sync — met: SyncComponentTests 17/17 green re-run; the diff touches no profile-test line; E2, E3, E4, E10, E15
  catch the key lines. Finding 2 is the held-file clause of the Decisions, unproven.
- Reprocess pin — met: ActivitiesComponentTests 32/32 green re-run; E5 turns it red; the `passes-at-base` comment is
  right (the projection read the table at BASE; the change keeps that behaviour).
- Red first, shown in the report — pending: the report; at BASE the mechanism is confirmed by inspection (the base
  `ListSettings` else-branch reports any other name under `settings/` as a problem; the base sync list has no
  override table, so database 2 gets 0 rows). Not re-run as an experiment (call cap).
- Docs — met: DATA.md names directory, shape, precedence, removal and restore order; DATA-MODEL.md :238 drops
  "Not round-tripped … yet" for this table and keeps `day_tags`; :285 lists it; Makefile help and SeederUsage updated.
- Falsifier experiments (a)-(d) — met: run in the falsify worktree; (a) E1, (b) E3, (c) E4, (d) E5, all caught.
- `make check` then `make check-task` — pending: the implementer runs them after this round.

### Observations
none

### Not reviewed
none — every branch line the change adds has a caught row except the two escaped guards (findings 1-2); red-first
at BASE and `make check-task` belong to the report and the implementer, as above.

## Round 2 — 881c9714 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran round 1's two escaped guards as mutations in the falsify worktree at 881c9714, plus the mock
rule's other two applications and the new activity-44 clause; I expected the fix commit's tests to turn red; all four
mutations went red — the `2026-02-30` InlineData row fails when the `TryParse` condition is neutered, and the extended
mock test fails when `WHERE {NotMock}` leaves the held-file SQL, the counts or the rows, or when `NotMock` wrongly
demands a raw row. Both round-1 findings are closed by tests that now catch.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Re-applied round-1 E8b: dropped the `TryParse` condition from the `updated_at` guard (file stages a default instant); ran all SettingsComponentTests | fix: ActivityWorkoutOverrideTable.cs:69-70 (target of the new InlineData row) | caught: `SeedShouldRefuseAnInvalidSettingsFileNamingItAndWriteNothingAsync` failed on the `2026-02-30T00:00:00Z` row — the file seeded (`activity_workout_overrides +1`, SUCCESS); 3 failed, 37 succeeded, the other two reds the same default-instant staging |
| E2 | Re-applied round-1 E9b: dropped `WHERE {NotMock}` from `HeldFileNamesSql`; ran all SyncComponentTests | fix: ActivityWorkoutOverrideSyncTable.cs:35 (target of the extended mock test) | caught: `SyncShouldNotWriteAnOverrideWhoseActivityTheDatabaseHoldsOnlyAsMockAsync` failed 1, succeeded 16 — the now-mock 43's file survives the second sync; deletion and empty-table tests unaffected |
| E3 | `NotMock` also required an existing `garmin_activity_raw` row (a plausible misreading of "mock-only" as "must be raw"); ran all SyncComponentTests | fix: ActivityWorkoutOverrideSyncTable.cs:21 (the new activity-44 clause: no raw row, never mock) | caught: the same mock test failed 1, succeeded 16 — the first sync's `[2, 2, 0, 0]` and `44.json` assertions go red, so the test pins the clause, not just the mock rule |
| E4 | `NotMock` dropped from `CountSql` and `RowsSql` (the mock rule's other two applications); ran all SyncComponentTests | bug class: tools/Autonomics.Seeder/Seeding/ActivityWorkoutOverrideSyncTable.cs (defect: a mock row's override reaching `data/`; other paths: counts and rows here, held-file in E2, seed-side refusals in round-1 E8, E16, E17) | caught: the same mock test failed 1, succeeded 16 — the first sync counts and writes the mock 42, so the `[2, 2, 0, 0]` and `42.json` assertions go red |

### Findings
none

### Outside the change
none

### Done-when
- Layout — met: ArchiveLayoutTests 33/33 green re-run at 881c9714; round-1 E6, E13, E14 stand (no layout change since).
- Seed — met: SettingsComponentTests 40/40 green re-run at 881c9714; round-2 E1 turns the new InlineData row red under
  the neutered guard, closing round-1 finding 1.
- Sync — met: SyncComponentTests 17/17 green re-run at 881c9714; round-2 E2 and E3 turn the extended mock test red,
  closing round-1 finding 2.
- Reprocess pin — met: ActivitiesComponentTests 32/32 green re-run at 881c9714; round-1 E5 stands (no change since).
- Red first, shown in the report — pending: the report; mechanism confirmed by round-1 inspection.
- Docs — met: verified in round 1; 881c9714 is test-only (`git diff --stat 887541a2..881c9714`: the two test files).
- Falsifier experiments (a)-(d) — met: round-1 E1, E3, E4, E5, all caught; production code unchanged since.
- `make check` then `make check-task` — pending: the implementer runs them after this round.

### Observations
none

### Not reviewed
none — the diff since 887541a2 adds no production branch (test-only), so round 1's branch table stands; both escaped
guards now have caught rows (E1, E2), all three applications of the mock rule are mutated (E2, E4), and the new
test's 44 clause too (E3).
