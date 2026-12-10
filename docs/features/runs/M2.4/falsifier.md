# M2.4 — falsifier

## Round 1 — 487a292 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree I replaced `PersistKeysToDbContext<AutonomicsDbContext>()` with
`PersistKeysToFileSystem(<shared temp dir>)`, a store that persists across restarts but is not the database, and I
dropped `.IsRequired()` from the `xml` mapping. I expected the row-count test and the other-database test to go red,
the restart test to stay green, and the schema test to go red on nullability. That is what happened.
`DataProtectionComponentTests` showed 2 failed / 1 passed: `KeyRingShouldBeOneRowInTheMainDatabaseAsync` failed on
`xml.Count` and `ProtectedTextShouldNotOpenOnAnotherDatabaseAsync` failed because `Unprotect` did not throw.
`SchemaMappingTests.MainContextShouldMatchTheMainMigrations` failed with `"data_protection_keys.xml text null"` against
`not null`. The unmutated HEAD class showed 3/3 passed, 0 `warn:` lines in the output.

### Findings
none

### Done-when
- grep `PersistKeys|data_protection_keys` in src db — met: the migration (CREATE/DROP), the mapping
  (`AutonomicsDbContext.cs:276`) and the registration (`StorageServiceCollectionExtensions.cs:73`), plus test lines.
- second Failing-example grep and the "Where the Data Protection key ring" grep — met: both exit 1, no output.
- SchemaMappingTests cover and list the table — met: the list at `SchemaMappingTests.cs:45` includes it. My
  nullability mutation turns `MainContextShouldMatchTheMainMigrations` red, so the table is really compared.
- three DataProtectionComponentTests on real Postgres through the real registration — met: 3/3 green at HEAD.
  The two that matter go red under a non-database persistent store (above). The restart test cannot fail on its own,
  which the brief already notes.
- no `warn:` line in `make test` — partly checked: the DP class logs 0 `warn:` lines. I did not run the full suite.
  `make check-task` will cover it.
- nothing under `deploy/` and not `Program.cs` — met: `git diff --name-only 6dc842df..HEAD` matched neither.
- the report asks for a note on M0.10 — pending: the report is written after `make check-task`. The drill is not
  implemented yet, so the docs' "including `data_protection_keys` like any table" depends on that note.
- `make check` then `make check-task` — `make check` was reported green. `make check-task` is not run yet; the
  implementer runs it next.

### Observations
- No test pins `DataProtectionApplicationName = "Autonomics"`. Renaming it would orphan every protected payload, and
  every test would still pass, because all hosts share the name. The brief does not ask for such a test, so this is
  informational.
- The range `6dc842df..HEAD` also contains `docs/features/briefs/M4.11.md` (an architect workflow commit, not the
  implementer's work).
- In the DATA-MODEL.md §7 paragraph, the line "M2 adds `garmin_auth_state`. Every migration has a working `down`, and
  `db/schema.sql` is" is now shorter than the others. Reflowing it is cosmetic.
- The falsify worktree `/tmp/autonomics/Autonomics/worktrees/falsify` still holds my two mutations, because the
  revert (`git checkout -- src`) was denied by the permission classifier. Reset it before reusing it.

### Not reviewed
- The full `make test` output for `warn:` lines (only the DP class was run).
- Whether the package's transitive EF Core version matches Npgsql's 11.0.0. The build is green and I did not inspect
  the lock.
