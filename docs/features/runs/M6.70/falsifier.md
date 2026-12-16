# M6.70 — falsifier

## Round 1 — 8b8b3fe8 (first pass)
**CODE:** n/a (T1 fix group)
**Class:** -
**TASK (M6.70):** GO
**TASK (M6.71):** GO
**Experiment:** I rerouted the probe-failure branch of `RunDailyAsync` back through `FailCall` (base behaviour) in the
scratch worktree; I expected the three new tests to go red, and all three did: the keep-succeeded test failed at
`run.Status.ShouldBe(SyncRunStatus.Succeeded)` (the run went Partial), the counting test failed at
`JsonNode.DeepEquals … should be True` (failed_steps carried the sleep entry, the claim's exact red), and the
Rejected test failed with a Partial run. I then mutated the fix itself — a non-outage reset
(`else { _outages = 0; }`) and a double count (`_outages += 2`) — and the Rejected-reset test and the
counting test went red on the right assertions respectively. Every Done-when re-run matched the claim's numbers.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | probe branch → `FailCall(failed.Failure, "sleep", probe, failed.Step)` (base) | fix: src/Autonomics/Sync/SyncRunner.cs:382-400; Done-when M6.71-1 | caught: `FailedProbeShouldKeepTheRunSucceededAsync` red at its Status assert (run Partial) |
| E2 | added `else { _outages = 0; }` for non-outage probe failures | bug class: probe resets the outage count (Done-when M6.71-2) | caught: `RejectedProbeShouldNotResetTheOutageCountAsync` red (run Partial, not Failed) |
| E3 | `_outages += 2` in the probe branch | Done-when M6.71-2 (no double count) | caught: counting test red — actual `…at sleep 2026-12-10` (stopped at probe) vs expected `…at summary 2026-12-09` |
| E4 | E1 mutation + all three new tests | Done-when M6.71-2 (red-first proof) | caught: all three red at base; test 2 fails `JsonNode.DeepEquals … should be True`, matching the claim |
| E5 | word-list diff of the re-wrapped Window bullet and cool-down lines, BASE vs HEAD | Done-when M6.70-1 | caught: word-identical; `tools/check.py wrap docs/architecture/GARMIN.md` GREEN |
| E6 | `grep -n '\$"'` SyncComponentTests.cs, minus lines with `{` | Done-when M6.70-4 | caught: no matches (exit 1) |
| E7 | `tail -c 8` on the migration + its `git diff` | Done-when M6.70-3 | caught: file ends `);\n`; the diff is the newline only |
| E8 | read SyncService's backfill job and `RunBackfillActivitiesAsync` against GARMIN.md :304-309 and :335-338 | Done-when M6.70-1 | caught: the job runs per chunk `RunAsync(…, SyncTrigger.Backfill, …)` with a pause; pages list from 0 to the window; ~600 ≈ Σ(30·k)/100 over 61 chunks |
| E9 | re-ran the three component classes, Autonomics.Tests `*SyncRunner*`, `make check` | Done-when M6.70-5, M6.71-3 | caught: 89/0, 9/0, 21/0; exit 8 "No tests ran" (no such file); check GREEN |
### Findings
none
### Outside the change
none
### Done-when
**M6.70**
- GARMIN.md :304 rule, re-wraps, cost line — met: E5 (word-identical, wrap GREEN), E8 (job code matches the sentences)
- `Makefile:365` help shows `BASE_URL=https://localhost/autonomics` — met: help line now matches the curl default at :368
- migration trailing newline — met: E7
- empty `$"..."` → plain strings — met: E6
- wrap GREEN, `make check` green, SyncComponentTests green — met: E5, E9 (89/0), make check GREEN
- falsifier experiment — met: the brief asks for none beyond the greps; the greps ran (E6)
- `make check-task` green — pending: the implementer runs it after this round's GO (the falsifier never runs it)

**M6.71**
- failed probe increments the outage counter only — met: SyncRunner.cs:384-400 (IsOutage increments only, no `Fail`, no
  failed_steps entry, no reset) plus the three tests, each discriminated by E1-E3
- red-first test — met: SyncComponentTests.cs:663, :680, :699; all red at base (E4), green at HEAD (E9)
- SyncNow + Sync green, Autonomics.Tests `*SyncRunner*` green, `make check` green — met: 9/0, 89/0, check GREEN (E9);
  no SyncRunner unit test file exists (the Touch is conditional), so the filter item is vacuous
- falsifier experiment (FailCall again → partial-run assertion red) — met: E1
- `make check-task` green — pending: the implementer's gate, after this round's GO
### Observations
1. The new tests live in SyncComponentTests, not SyncNowComponentTests: SyncNowComponentTests stubs ISyncService with
   RecordingSyncService (SyncNowComponentTests.cs:29-30) and cannot observe SyncRunner or a stored run; the brief's
   Touch covers "the SyncNow/Sync component test files" and the red-first item names no class. The brief's Failing
   example names the SyncNow filter, though: that class is 9/9 at HEAD without the new case.
2. The session-stop probe paths (RateLimited/Blocked/Outage/Unauthorized, incl. the RefreshStop sub-branch,
   SyncRunner.cs:393-401) are implemented but untested; no Done-when item asks for them and they mirror FailCall's
   Stopped handling exactly.
3. Commit 7c52351 (M6.70) restated GARMIN.md's probe/outage sentences before 8b8b3fe (M6.71) changed the code; the two
   land together and HEAD is consistent; M6.71's brief delegates GARMIN.md sync sentences to M6.70.
4. `dotnet test --project src/Autonomics.Tests --filter-class '*SyncRunner*'` exits 8 "No tests ran": no source file
   matches under src/Autonomics.Tests, so the Done-when item is vacuously met; SyncRunner is covered end-to-end by the
   three component classes.
### Not reviewed
`make check-task` (the implementer's gate, runs after this round); suites outside the sync classes; visual baselines
and images (the diff has none).