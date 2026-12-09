# M0.7 — falsifier

## Round 1 — b1e4b0d (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In SyncCommand.WriteIfChangedAsync I changed the "file exists and has the same bytes" check to just
`File.Exists(file.Path)`, so an existing file is never rewritten, whatever its bytes. I expected a component test to go
red. All 33 component tests stayed green. I also added odd inputs to the fixed-point test: NBSP, U+2028, U+FEFF,
private-use and DEL inside a string, an emoji in a key, the numbers `1E+2`, `1e-7`, a 30-digit integer and `-1.0e0`,
and an LF-only CSV with no newline at the end. That test passed with the new counts, so the fixed point holds. Last, I
changed the table's NameWidth from 21 to 22. All 33 tests stayed green: no test pins the layout of the seed table.
### Findings
1. The "rewrite a file whose bytes differ" branch has no test. Sync can skip every existing file and the suite stays
   green. That branch is the archive-refresh purpose of the task, and DATA.md describes it: "the first sync after
   `make data-import` rewrites the POC-formatted JSON". The fixed-point test only proves the other direction (equal
   files are skipped, new files are written). The sync-back-into-A test only asserts the fitindex row. Shown by the
   mutation above; `dotnet test --project tools/Autonomics.Seeder.ComponentTests` gives 33/33 passed. Smallest fix:
   after a sync, overwrite one synced daily file with POC-style bytes and one with a same-length change (to kill a
   length-only shortcut), sync again, and assert that the `garmin_daily_raw` Written count is 2 and both files equal
   the canonical bytes again. Also assert that no `.tmp` file is left in the directory.
2. (TASK) Done-when says the docs describe the real behaviour "(no "M0.7")". `docs/infra/DATA.md:53` still reads
   "`make db-sync` and `make blob-sync` (M0.7) are the reverse". Shown by
   `grep -n "M0.7" docs/infra/DATA.md`. Smallest fix: drop "(M0.7)".
3. (TASK) The brief says to state the escaping in DATA-MODEL.md section 6, and the statement is wrong. It says
   non-ASCII characters in the basic plane "stay as UTF-8". The relaxed encoder actually escapes U+00A0 (NBSP), U+2028,
   U+FEFF, private-use characters (U+E000), unassigned code points (U+0378) and DEL/C1 (U+007F, U+0085). I checked this
   with a throwaway program (`/tmp/autonomics/Autonomics/esc`) that runs the same JsonWriterOptions. NBSP is plausible
   in Garmin text. The output is still deterministic, so the fixed point holds. Smallest fix: say "non-ASCII characters
   stay as UTF-8 except non-printing ones (NBSP, line/paragraph separators, BOM, private-use, unassigned, DEL and C1),
   which are written as `\uXXXX`". Optionally pin NBSP in the escaping unit test.
### Done-when
- Fixed-point component test — met. The test passes, and with my extra odd inputs (6 daily, 5 CSV) it passes too. It
  asserts non-empty trees and file counts.
- Canonical-literal, FitIndex-sha-skip, dry-run and negative-id refusal component tests — met. They exist and pass
  (33/33 at HEAD in the worktree).
- Canonical writer unit tests — met: `dotnet test --project tools/Autonomics.Seeder.Tests` gives 38 passed.
- SyncShouldFailUntilItIsImplementedAsync replaced — met (removed). I did not reproduce red-at-base myself.
- Makefile help, SeederUsage and DATA.md describe the real behaviour — NOT met: DATA.md still names "(M0.7)" (finding
  2). Makefile and usage are fine.
- `make check` / `make check-task` green — not run by me (implementer's gate).
### Observations
- I read the seed table output and it is byte-identical: the same widths, headers, cells and 5 number columns. No
  test pins it, though: the NameWidth mutation stayed green. That gap existed before this change.
- `CanonicalJson.cs` summary: the `<c>…</c>` example shows a literal emoji where the escaped form
  `😀` is meant.
- The FitIndex refusal regex (any safe name, not only neutral ones) and REPEATABLE READ / READ ONLY have no tests. The
  claim says so.
- `JsonDocument.Parse` uses the default depth limit (64), so a jsonb row nested deeper aborts the whole sync. Seed has
  the same limit, so only rows that come from outside seed could hit it.
- The working tree's diff includes an uncommitted `docs/features/briefs/M0.3.md` change. It is not part of this task's
  commits.
### Not reviewed
I did not check the red-at-base claim for 8e56d7b, the progress output, or cancellation (torn-file) behaviour with an
experiment.

## Round 2 — a1b99a8 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round 1 mutation in `WriteIfChangedAsync` (rewrite only when the file is missing). I
expected the new test to go red. `SyncShouldRewriteAFileWhoseBytesDifferAndLeaveNoTemporaryFileAsync` failed, and only
that test failed. A length-only compare (no byte comparison) made the same test fail on its own. Last, I wrote through
`File.Copy` and kept the temporary file: four tests failed, the new one among them, because the leftover `.tmp` was
caught.
### Findings
none
### Done-when
- Fixed-point, canonical-literal, FitIndex-sha-skip, dry-run, refusal and rewrite component tests — met. At a1b99a8 in
  the worktree, `dotnet test --project tools/Autonomics.Seeder.ComponentTests` gives 34 passed.
- Canonical writer unit tests — met: 38 passed. The escaping test now pins the no-break space as ` `.
- Makefile help, SeederUsage and DATA.md describe the real behaviour with no "M0.7" — met:
  `grep -n "M0.7" docs/infra/DATA.md` prints nothing.
- The DATA-MODEL section 6 escaping statement now matches what I measured in round 1 (no-break space, U+2028,
  U+FEFF, private use, DEL and C1 are escaped).
- `make check` / `make check-task` — the implementer reports `make check` GREEN; `make check-task` is still to run.
### Observations
- DATA-MODEL.md now has two blank lines before `## 7. Migration path`. This is cosmetic.
- The unassigned code points I measured (U+0378) are covered only by "invisible or unassigned ones". That is accurate
  enough.
### Not reviewed
I did not run an experiment on the progress output or on cancellation. I did not reproduce red-at-base (the same as
round 1).
