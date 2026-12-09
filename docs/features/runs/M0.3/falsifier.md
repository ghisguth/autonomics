# M0.3 — falsifier

## Round 1 — 13cc932 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated the mapping and the migration in the worktree
`/private/tmp/autonomics/Autonomics/worktrees/falsify` (10 mutations, one at a time,
`dotnet test src/Autonomics.Tests`) and expected the schema tests to go red on each; 9 of 10 went red and the only
survivor (C) is
outside what the brief asks the test to lock. Results: (A) dropped `HasColumnType("timestamp without time zone")` on
`start_time_local`: red. (B) `FitSha256` made `required string`: red. (C) `fitindex_uploads.id` made
`ValueGeneratedNever()`: **stayed green**. (D) removed the whole `upload` mapping hunk (the case the implementer did
not measure): red in two tests (`FitIndexUploads`/`Id`, not `fitindex_uploads`/`id`). (E) SQL
`fit_sha256 text NOT NULL`: red. (F) removed `DROP TABLE garmin_activity_raw` from down:
`EveryMigrationShouldDropWhatItCreates` red. (G)
PK reduced to `(date)`: red. (H) EF `json` instead of `jsonb`: red. (I) SQL `payload text`: red. (J) an extra EF
shadow column: red (set equality holds in both directions). I also ran dbmate create/up/rollback/up/drop on a separate
scratch database (`autonomics_m03_falsify`), under the lock: all succeeded, `\dt` lists the 6 tables, and the CHECKs
and the unique constraint reject a bad `endpoint`, a bad `source`, a bad profile `kind` and a duplicate `sha256`.
`git status` stayed clean.
### Findings
none blocking.
### Done-when
- Migration `20261208000100_raw_landing.sql` with the four tables, CHECKs, index, no instant defaults, and a down that
  drops them in reverse order: met (diff read; `\d garmin_activity_raw` shows the types, the btree index and the
  CHECK; the 20 endpoint keys match GARMIN.md §3).
- dbmate up, rollback, up on a scratch database, repo left clean: met (re-run by me on a separate scratch database,
  exit 0, `git status` clean). The implementer still has to paste their outputs into the report.
- Four entities, four DbSets and explicit mappings: met (diff).
- `SchemaMappingTests.cs` compares both contexts with the DDL (table set, columns, normalised types, nullability, PK)
  and checks that down drops what up creates: met (mutations A, B, D to J). It also covers `sync_runs` and
  `activity_fit_blobs`: met (in the dumps of mutation D; blob test green). The brief's "fails at Base" became "only
  the new raw-table test is red at Base", as the claim says. That is acceptable: the brief's premise was wrong, not
  the test.
- DATA-MODEL.md headings say "exists" and §7 names the migration: met (`grep -n "— exists"` lines 22, 31, 40, 48; §7
  diff).
- `make check-task` and `make migrate` with the Failing example: not run yet. This is expected: they come after the
  stamp, and `make check-batch` re-proves the migrate step.
### Observations
1. Mutation C survives: the test does not lock value generation. A `bigserial` key wrongly mapped as
  `ValueGeneratedNever` (or a natural key such as `activity_id` mapped as generated) would only show up on the first
  insert. The brief's list of assertions does not include generation, so this is not a NO-GO. It would be cheap to add
  `ValueGenerated` to `DescribeModel` and map `bigserial`/`serial` to "on add".
2. CHECK constraints, UNIQUE and indexes are not compared (the claim says so too). The parser only reads
  `CREATE TABLE`. A later `ALTER TABLE ... ADD COLUMN` will make the test fail loudly (EF has a column the parser does
  not
  see), so the parser needs to learn ALTER when M1 first uses it. That failure is noisy, not silent.
3. The analyzer failure the implementer hit in a `/tmp` worktree is a path-alias problem, not a code problem: building
  under `/tmp/...` produces SA1633 and similar errors because `.editorconfig` does not match the `/private/tmp/...`
  source paths. Building from `/private/tmp/autonomics/...` is green (11 passed).
### Not reviewed
`make check-task`, and `make migrate` on the shared local `autonomics` database (left to the implementer and the batch
gate).
