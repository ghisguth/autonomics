# M6.76 — falsifier

## Round 1 — cd47be5b (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I deleted the zero-row guard in `RemoveStaleFilesAsync` so an empty-table sync deletes unconditionally;
I expected the new component test to go red on the dry-run row; it failed with `dry.Row("hr_zone_profiles")` `[0,0,0,0]`
but was `[0,0,0,2]` — the guard is the load-bearing line, and the test catches its removal.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Made the zero-row guard never fire (`&& false`), so an empty-table sync deletes without the check; ran the new test | fix: tools/Autonomics.Seeder/Commands/SyncCommand.cs:148 | caught: test red, `dry.Row("hr_zone_profiles")` was `[0,0,0,2]` not `[0,0,0,0]` |
| E2 | Removed the `refusedRemovals` warning-badge loop; ran the new test | Done-when 1 | caught: test red, `dry.Output.ShouldContain("WARNING")` failed, no badge printed |
| E3 | Made the guard ignore the flag (`(!forceEmptyRemoval \|\| true)`), so `--force-empty-removal` no longer removes; ran the new test | Done-when 1 | caught: test red, `forced.Row("hr_zone_profiles")` was `[0,0,0,0]` not `[0,0,0,2]`, files kept |
| E4 | Made the success-badge removed-count always empty (`removed > 0 && false`); ran the new test | Done-when 1 | caught: test red, `forced.Output.ShouldContain("removed 2 file(s)")` failed |
| E5 | Dropped the `Seeder:ForceEmptyRemoval` entry from `CommandLineArgumentParser.Parse`; ran the parser test | Done-when 3 | caught: test red, `KeyNotFoundException: Seeder:ForceEmptyRemoval` |
| E6 | Made the guard skip dry-runs (`&& !dryRun`), so a dry run against the empty table reports `Removed=2` instead of refusing; ran the new test | bug class: SyncCommand.RemoveStaleFilesAsync dry-run path into the empty-table wipe | caught: test red, `dry.Row("hr_zone_profiles")` was `[0,0,0,2]` and no WARNING in the dry run |
### Findings
none
### Outside the change
none
### Done-when
- Failing example re-run — met: ran the brief's repro at cd47be5 against the local zero-row DB (`hr_zone_profiles` count
  0) into a temp dir holding `2026-01-01.json` + `2026-06-01.json`. Non-forced: row `hr_zone_profiles │ 0 │ 0 │ 0 │ 0`,
  `WARNING  Refused to remove 2 archive file(s) of hr_zone_profiles: ... Pass --force-empty-removal ...`, exit 0
  (SUCCESS badge), `ls` lists both files. With `--force-empty-removal`: row `│ 0 │ 0 │ 0 │ 2 │`,
  `SUCCESS  Wrote 0 file(s), removed 2 file(s) from 6 tables.`, `ls` empty.
- Red first, then green (`SyncShouldRefuseToRemoveTheWholeProfileArchiveWhenTheTableIsEmptyAsync`) — met: green at
  cd47be5 (1/1); red reproduced by E1 (guard removed → `[0,0,0,2]`), matching the claim's base failure.
- `ParseShouldReadCommandDataAndFlags` gains `--force-empty-removal` and asserts `Seeder:ForceEmptyRemoval` is `True` —
  met: green (full class 4/4); red via E5 (`KeyNotFoundException`).
- Falsifier experiment in the scratch worktree — met: E1 restored the delete-without-the-check path; the new test went
  red with the files gone.
- Existing suites stay green — met: `SyncComponentTests` 13/13, `CommandLineArgumentParserTests` 4/4 (fully-qualified
  `--filter-class`).
- `make check` then `make check-task` green — implementer gates; `make check` claimed green twice, `make check-task`
  runs after this round (not re-run here per the falsifier role).
- SPA brief: none — met: no SPA/route/shot change, no PNGs in the diff.
### Observations
Scope and Contracts hold: the diff touches exactly the eight Scope files, no do-not-touch file (`HrZoneProfileTable.cs`,
`ISyncTable.cs`, `Makefile:246`, `SeederUsage.cs:21` blobs-sync line all untouched), no analyzer suppression, no
`check.py`/`check.toml` edit, no hardcoded external host. Exit code stays 0 on refusal and the success badge only gains
`, removed R file(s)` when R>0, as documented. Main has since moved to 2fbe851; `git diff cd47be5..HEAD` over the eight
diff files is empty, so the reviewed code is unchanged.
### Not reviewed
`make check` and `make check-task` (the implementer's gates, run after this round).
