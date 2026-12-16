# M6.77 — falsifier

## Round 1 — 4db6a795 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.77):** GO
**TASK (M6.78):** GO
**TASK (M6.79):** GO
**Experiment:** In the falsify worktree I dropped the '.'-strip in `integrityTitle` (E1: expected the
integrity pins red; 6 failed — delete-500 pin, the one-sentence test, the save-500 pins), dropped
`refreshStoredWrite` from each integrity onError (E2/E3: expected one red each; exactly the new zone
and rules-save 500 tests failed), dropped the delete branch's refresh on the same 500 (E4: the
delete-500 test failed — that path's refresh is pinned), and restored `full = Days == 7` (E5: both
new empty-week tests failed, exit 2). Every Done-when count re-ran at HEAD and matched the claim.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `.`-strip in `integrityTitle`; vitest | Done-when M6.77 | caught: 6 tests red |
| E2 | Dropped zone-save `refreshStoredWrite`; vitest | Done-when M6.78 | caught: 1 red (zone 500 test) |
| E3 | Dropped settings-save `refreshStoredWrite`; vitest | Done-when M6.78 | caught: 1 red (rules-save 500 test) |
| E4 | Dropped the delete-branch `refresh()` | bug class: stale stored-write 500 state | caught: delete-500 red |
| E5 | Restored `full = Days == 7`; Analytics.Tests | Done-when M6.79 | caught: 2 red (empty-week tests) |
### Findings
none
### Outside the change
none
### Done-when
- M6.77 period stripped, pins updated, new case red at base — met: E1; the pinned text reads the joined sentence
- M6.77 one helper in api/queries.ts, three call sites — met: `git grep activityResources.map` hits only
  `api/queries.ts:54`; the three sites call `invalidateActivityQueries`
- M6.77 M4.41 success test names "activities"; delete-reprocess asserted directly — met: the delete/rules tests
  iterate `activityResources` (includes "activities"); the controller test asserts the factory call and the title
- M6.77 controller cleanups — met: `TryParseRouteDate` serves PUT+DELETE; the continuation is indented;
  `SettingsStore.ActivitiesLockSql` is used by `ReprocessService.LockAsync`; the tests are renamed OnDelete
  with passes-at-base comments
- M6.77 tests green — met: vitest src/settings 99 passed; unit '*Settings*' 23; ComponentTests
  '*SettingsComponentTests*' 106; make check GREEN
- M6.77 falsifier experiment — met: E1
- M6.78 refresh + draft reset + Apply pointer after a stored-write 500, red first — met: E2/E3; the new tests
  pin GETs >= 2, the throttle and body-goal invalidation, and the draft reset
- M6.78 ANALYTICS.md says saving reprojects — met: the §4 rule-changes bullet is rewritten (PutAsync runs the
  reprocess; a 500 keeps the write stored)
- M6.78 dead retry/range removed — met: the diff removes them; the full client suite passed (1203)
- M6.78 one SQL helper replaces the copies — met: `TestSql.cs`; all 11 Amendment files moved; ComponentTests
  683 and Seeder.ComponentTests 85 passed at HEAD
- M6.78 tests green — met: vitest 99; ComponentTests 106; make check GREEN
- M6.78 falsifier experiment — met: E2/E3
- M6.79 empty-week rule in Analytics for digest and baseline — met: `WeeklyRollups.IsEmpty` filters `full`,
  which serves W, the baseline and `Weight(full)`; the doc comment names M6.80
- M6.79 Load sentence period per the Amendment — met: Load loses '.'; the SPA pin is updated
- M6.79 MarkdownReportTests fixtures computed — met: built by `WeeklyDigest.Calculate` via `DigestWeek`
- M6.79 LoadClause `<= 0` — met: the diff
- M6.79 tests green — met: Analytics '*WeeklyDigest*' 36; the Amendment's digest component path:
  filter-method '*Digest*' 2, '*WeeklyComponentTests*' 12, '*ExportComponentTests*' 12 (no class matches
  '*Digest*'); make check GREEN
- M6.79 falsifier experiment — met: E5
- make check-task (all three) — not run by the falsifier (the process runs it after this GO); claimed green
### Observations
- The M6.79 Done-when names a ComponentTests `--filter-class '*Digest*'` that matches no class; the Amendment's
  checked paths (Weekly/Export classes) were run instead. The claim discloses this.
- The M6.77 brief's experiment predicted three red pins; with M6.78's message in place six go red (E1).
  The claim anticipated this.
- The delete-500 path keeps the older `refresh()` (activity queries included) where `refreshStoredWrite`
  skips them; pre-existing, outside the brief's save-path scope, harmless.
### Not reviewed
- `make check-task` and `make visual` not re-run (post-GO gate; no PNG in the diff). Red-at-base not
  re-verified independently; E1-E5 reproduce the base behaviour and go red.

## Round 2 — 3c04c705 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.77):** GO
**TASK (M6.78):** GO
**TASK (M6.79):** GO
**Experiment:** In the falsify worktree I reverted the test's body readings back to `[]` in
WeeklyShouldLetALongZ2RunReachTheDigest (E1: expected red on the empty digest; it failed on
`result.Digest` — the fix is what makes it pass, the test is not vacuous), neutered the production
LongRun branch in `WeeklyDigest.Calculate` with `&& false` (E2: expected red; it failed — the fixed
test still pins that a long-Z2 run reaches the digest), and walked the other two paths into the
empty-week defect class by emptying W's week (E3) and shrinking the baseline below two weeks (E4:
both expected red; both failed on `result.Digest`). Full Analytics.Tests at HEAD: 579 passed,
0 failed, matching the claim. The diff since round 1 is this one test file; nothing verdict-relevant
changed, so M6.77/M6.78 carry round 1.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted `Calculate(..., body, runs)` to `Calculate(..., [], runs)` in the fixed test; single-test run | fix: src/Autonomics.Analytics.Tests/RollupsTests.cs:524 | caught: 1 red — `result.Digest` empty, `ShouldHaveSingleItem` fails |
| E2 | `&& false` on the LongRun add branch in `WeeklyDigest.Calculate`; single-test run | fix: src/Autonomics.Analytics.Tests/RollupsTests.cs:508 (the changed test) | caught: 1 red — no LongRun observation, `ShouldHaveSingleItem` fails |
| E3 | Dropped the 2026-12-07 body reading so W's week is empty; single-test run | bug class: empty-week rule silently empties the digest (fixture paths) | caught: 1 red — W skipped, older week yields no observation, `ShouldHaveSingleItem` fails |
| E4 | Kept body readings only for the last two weeks (baseline < 2); single-test run | bug class: empty-week rule silently empties the digest (fixture paths) | caught: 1 red — `baseline.Count < 2` early return, `ShouldHaveSingleItem` fails |
### Findings
none
### Outside the change
none
### Done-when
- M6.77 (all items) — carried from round 1: `git diff 4db6a795..3c04c70` touches only RollupsTests.cs
- M6.78 (all items) — carried from round 1: same test-only diff
- M6.79 empty-week rule, Load sentence, fixtures, LoadClause — carried from round 1 (code unchanged)
- M6.79 tests green — met at HEAD: full `dotnet test src/Autonomics.Analytics.Tests` 579 passed,
  0 failed (round 1 ran a filtered subset; the whole project now passes, the make check-task failure is fixed)
- M6.79 falsifier experiment — met: E1-E4 (the changed test goes red on the reverted fix, the neutered
  LongRun path, the empty-W path and the small-baseline path)
- make check-task (all three) — not run by the falsifier (post-GO gate); claimed GREEN after the fix commit
### Observations
- Round 1's observations (the '*Digest*' filter-class mismatch; the delete-500 refresh difference)
  are unchanged by this diff and still stand.
- `dotnet test --filter` does not work on this xUnit v3/MTP project (exit 5, handshake failure);
  `-- --filter-method <fully-qualified-name>` works. Informational for later rounds.
### Not reviewed
- `make check` / `make check-task` not re-run (post-GO gate); vitest and ComponentTests not re-run —
  the diff is one C# test file they do not cover.