# M0.5 — falsifier

## Round 1 — f9b80a3 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** In the worktree I mutated four lines the implementer's list did not cover and ran the component suite
each time: dropped `fetched_at = excluded.fetched_at` from the merge (UpdateOnlyChanged went red), let Classify compare
only `meta` (ZipChanged went red), set the dry-run After to Before (DryRun went red), dropped
`source = excluded.source` (all 19 stayed green; see Observations). I then added two archive cases to the
InvalidArchive theory. A daily file `{"text": "a\ud800b"}` (a lone surrogate) gets past `JsonPayload`, Postgres
rejects it in COPY, and the run exits 1 with "Seeder failed: 22P02: invalid input syntax for type json" and no file
name. An activity file `0044_meta.json` with `activityId` 44 is accepted and the run exits 0. Both are findings 1
and 2.
### Findings
1. A content error that jsonb rejects, other than `\u0000`, does not name its file. The brief says "a content error
   names its file", and `JsonPayload`'s summary says it refuses "what jsonb cannot hold". A lone UTF-16 surrogate escape
   (`\ud800`, or a lone `\udc00`) passes `JsonDocument.Parse` and the NUL regex. Postgres then fails the COPY
   (22P02), and the generic host catch prints "Seeder failed: 22P02 …" with only "COPY stage_garmin_daily_raw, line 2"
   in the log. The run still rolls back and exits 1. — add
   the theory case `a\ud800b` for `garmin/metrics/hrv/2026-01-09.json`
   to `SeedShouldRefuseAnInvalidArchiveWithNothingWrittenAsync` and run the component tests: red. Smallest fix: in
   `JsonPayload.ReadAsync`, walk the parsed document and call `GetString()` on every string value and property name.
   System.Text.Json throws `InvalidOperationException` on invalid UTF-16. Map that to `ArchiveInvalidException`
   ("… holds an invalid \u escape"), and add the case above to the theory.
2. `TryParseActivityMetaName` accepts leading zeros (`NumberStyles.None`), so the layout's parse and build do not
   round-trip. `0044_meta.json` with `activityId` 44 is staged as id 44, and its zip is looked up as `44.zip`, so a
   `0044.zip` next to it is ignored and `fit_sha256` is silently null. If `44_meta.json` exists too (M0.7's
   `ActivityMetaPath(44)` writes that name), the stage holds key 44 twice. The merge then fails with "ON CONFLICT DO
   UPDATE command cannot affect row a second time", a database error that names no file. The brief makes
   `ArchiveLayout` "the only code that knows archive paths and names (parse for seed, build for M0.7's sync)", and
   says names are checked from the listing first. — add the theory case
   `("garmin/activities/0044_meta.json", {"activityId": 44, …}, "garmin/activities/0044_meta.json")`: the run exits 0
   (red). Smallest fix: in `TryParseActivityMetaName`, also require
   `activityId.ToString(CultureInfo.InvariantCulture) == stem`, and add `("042_meta.json", false, 0L)` to
   `ActivityMetaNamesShouldParseTheIdBeforeTheSuffix`.
### Done-when
- `make db-seed` loads every table, all sources are `archive` — met. Local DB (read-only query): daily 60,896,
  activity 1,493, profile 3, fitindex 2. No row has a source other than `archive`, and no `fit_sha256` is null. The two
  fitindex rows are `tape-b68a4b6fad3e.csv` and `scale-5a39eecb2eb3.csv`, both with a BOM. I did not reproduce the
  first run's Inserted column, because I may not truncate the local DB. The component test
  `SeedShouldLoadEveryRawTableFromTheArchiveAsync` covers it.
- Second run: Inserted 0, Updated 0, `fetched_at` unchanged — met. `make db-seed DRY_RUN=1` on the seeded DB printed
  Inserted 0, Updated 0, Unchanged 60,896 / 1,493 / 3 / 2. `max(fetched_at)` was the same instant on all four tables
  (12:44:40Z), and the claim says that instant is from before its second run.
  `SeedTwiceShouldInsertAndUpdateNothingAsync`
  holds `fetched_at` equal.
- `DRY_RUN=1` prints the would-be counts and the DRY RUN badge — met. The badge and "Nothing was written." were
  printed, and the command exited 0. I could not test the "empty database, 0 rows after" part locally (no truncate).
  `DryRunShouldReportCountsAndWriteNothingAsync` covers it, and the dry-run After mutation turned it red.
- `make blob-seed` exits 1 with "'blobs-seed' is not implemented yet (task M0.6)." — met. The output had exactly that
  line and "command exited 1".
- Red-on-Base component tests (the 5 named) — met. All five exist with the assertions the brief lists, and I trust the
  implementer's red run at 0a585ba. In this round's worktree all 19 component tests pass, and each of my mutations
  turned the matching test red.
- Unit tests (name parsing, CSV kind, neutral name, Kind Unspecified) — met (`ArchiveLayoutTests.cs:21-96`).
- `make check` / `make check-task` — not run by me (the implementer runs them after GO).
### Observations
- Removing `source = excluded.source` from the merge keeps all 19 tests green. No test updates a non-archive row. The
  behaviour is correct, and the brief lists the overwrite of `sync` rows under "Found, not fixed". A test could seed one
  row with `source = 'sync'` and a different payload, then assert it becomes `archive`.
- Orphan `<id>.zip` files with no meta, and stray files in `garmin/activities/`, are skipped silently by `List()`.
  Nothing in the brief requires them to be reported.
- When the worktree is built through the `/tmp` symlink path (not `/private/tmp`), the build shows SA1101 errors in
  `src/Autonomics.Console`, apparently because `.editorconfig` sections match against the resolved path. This is an
  environment quirk, not this task's.
### Not reviewed
`ProfilePayloadTable.cs` (I read it only through `RawTable`), `ArchiveBuilder.cs` fixture details, and the SeedCommand
cancel path (exit 130). I did not run the unit suite myself.

## Round 2 — 78bc1a1 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I ran each removal at 78bc1a1 in the worktree with the component suite (21 tests). Removing the
`RequireValidStrings(document.RootElement)` call turned the new `a\ud800b` theory case red. Removing the
canonical-digits `string.Equals` in `TryParseActivityMetaName` turned the new `0044_meta.json` case red. Both
round-1 defects now fail the right way. I added two more cases: a lone low surrogate in a property name
(`{"a\udc00": 1}`) and one nested in an array of objects. Both exited 1 naming the file ("… is not valid UTF-8
JSON"), so the walk covers names and nesting. A third case I added, `garmin/profile_extra.json`, was my own mistake:
that path is outside `garmin/metrics/`, so it is out of scope and not a finding.
### Findings
none
### Done-when
- Unchanged since round 1 (all met; `make check-task` is still for the implementer to run). Only `JsonPayload.cs`,
  `ArchiveLayout.cs` and their tests changed.
### Observations
- A file with a lone surrogate is reported as "is not valid UTF-8 JSON". "Invalid \u escape" would be more exact.
  Wording only.
- The `JsonValueKind` switch lists every scalar kind as its own empty case, likely to satisfy an analyzer. Style only.
### Not reviewed
none beyond round 1's list
