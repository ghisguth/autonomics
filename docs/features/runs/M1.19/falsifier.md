# M1.19 — falsifier

## Round 1 — 917a6c6 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I did, in the falsify worktree, (A) change the same-date conflict check in `HrZoneProfileTable`
from `IS DISTINCT FROM` to `<>`, and (B) drop `AT TIME ZONE 'UTC'` from the `AppSettingsSyncTable` render and
make the 23514 catch never match; I expected the shipped suite to go red for each. B: 3 red
(`SyncShouldWriteTheSameBytesUnderANonUtcSessionTimeZoneAsync`, both `SeedShouldRefuseAProfileThatBreaksTheFloorsCheck`
cases). A: the shipped suite stayed green (58/58); only my throwaway probe (database holds the 2026-06-01 profile
with `note` null, the file has a note) went red: with `<>` the run exits 0, reports Updated 1 and `DO NOTHING`
keeps the old row. Unmutated HEAD refuses it correctly, with and without `--dry-run`.

### Findings
none blocking.

### Done-when
- Component tests, failing at Base — met: `dotnet run --project tools/Autonomics.Seeder.ComponentTests/...` at
  917a6c6 passes 58 shipped tests (plus 5 of my probes: 63/63). The fixed point (19 files, `[1, 1, 0]`/`[2, 2, 0]`,
  settings paths asserted, second sync unchanged), restore `[1, 0, 1, 0, 1]`/`[0, 2, 0, 0, 2]` with the exact instant
  and jsonb sections, repeat seed with a `note: null` profile Unchanged, dry run, untouched database writes no
  `settings/`, refusals (same date with other floors, floors CHECK with and without dry run, unknown key, null
  section, `settings/other.json`) and non-UTC `Timezone` all have tests. Mutation B shows two of them biting.
- `ArchiveLayoutTests` — met: Seeder.Tests 40/40; settings listed in date order, bad names, nested dirs and
  `settings/stray` reported.
- Docs, Makefile help, SeederUsage — met: DATA-MODEL §5 paragraph and §6 rule, DATA.md (data/ bullet, seed and sync
  bullets, export paragraph, new layout paragraph, sync file list), `Makefile` db-seed/db-sync help, usage lines.
  `settings/` really is skipped on export: `tools/data_archive.py` `PATTERNS` match no `settings/` path.
- Invented values, no values printed — met: fixtures use 190/50 and 188/52; the test asserts the output holds
  neither `invented note` nor `82.50`.
- `git grep -n -E 'app_settings|hr_zone' -- tools/Autonomics.Seeder` — 15 hits, the two seed and two sync tables.
- Scope: `git diff 695e406 --stat` touches nothing under `src/`, `db/` or `tools/data_archive.py`.
- `make check`/`make check-task` — not run by me (the implementer's gate).

My probes, all green at HEAD: an empty `settings/hr_zone_profiles/` seeds 0 profiles, exit 0, "6 tables"; an
`updated_at` with `+05:30` and 1 fractional digit seeds, syncs back as `...08:30:00.500000Z` and re-seeds Unchanged;
a saved row with `{}` sections plus a profile with an empty-string note round-trip into a fresh database and re-seed
Unchanged.

### Observations
- Test gap (not a Done-when item): no test covers a same-date conflict that differs only in a nullable `note`.
  Mutation A survives the suite and would make a seed report Updated 1 while keeping the old row. A single
  `[InlineData]`-style case (database note null, file note text) would lock the `IS DISTINCT FROM`.
- DATA.md still says "Idempotent (upserts)" for `db-seed`; profiles are insert-only and refuse a changed date.
- `data/settings` as a plain file (not a directory) is silently ignored, like any unknown top-level name today.

### Not reviewed
Full `dotnet format`/analyzers and the Python and vitest suites (left to `make check-task`).
