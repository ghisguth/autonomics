# M6.106 — falsifier

## Round 1 — 70359c95 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated each line the fix adds and ran the named test: E1 drops the pending-first
plan branch (brief a), E2/E3/E4 pull the covering check apart (brief b), E5 makes retry rows record
the resume again (brief c), E6 flips the loop's retry flag, E7 drops the first-chunk retry plumbing,
E8 removes the refused-plan break. I expected each to turn its test red; all did — E4, E5, E7 and E8
red by the 60 s completion wait timing out, because the job re-plans the pending retry forever. Tests
by alias: Skipped = SkippedRetryChunkIsFetchedFirstByTheNextBackfillAsync, Restarted =
RestartedBackfillShouldFetchTheStoredResumeRangeFirstAsync, GiveUp = GiveUpARetryDayThatFailsAgainAsync,
Walked = WalkedAfterARetryChunkShouldAlsoBeRetriedAsync.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped the pending-first branch | Done-when 1, fix: SyncService.cs:327 | caught: Skipped red on `windows.Count` |
| E2 | Covering `Id >` became `>=` | fix: SyncRunStore.cs:206 | caught: Skipped red on `windows.Count` |
| E3 | Dropped the covering range conditions | fix: SyncRunStore.cs:206 | caught: Skipped red on `windows.Count` |
| E4 | Dropped the covering check whole | fix: SyncRunStore.cs:206, brief (b) | caught: GiveUp red, timeout |
| E5 | Retry rows record the resume again | Done-when 1, fix: SyncService.cs:155 | caught: GiveUp red, timeout |
| E6 | Loop's `plan.Retry` always true | fix: SyncService.cs:414 | caught: Walked red on `windows.Count` |
| E7 | Dropped the Prelude retry plumbing | Done-when 1, fix: SyncService.cs:310 | caught: Restarted red, timeout |
| E8 | Removed the refused-plan break | fix: SyncService.cs:380 | caught: Restarted red, timeout |
| E9 | No run: `if (!covered)` both ways | fix: SyncRunStore.cs:209 | caught: via E2, Skipped red |
| E10 | No run: drop the status filter | fix: SyncRunStore.cs:197 | equivalent: succeeded rows carry no resume |
| E11 | No run: the pattern halves are total | fix: SyncRunStore.cs:203 | equivalent: rows filter both windows non-null |
| E12 | No run: the return carries pendingRetry | fix: SyncRunStore.cs:215 | caught: via E2, Skipped red |
| E13 | No run: the flag rides RunGatedAsync | fix: SyncService.cs:346 | caught: via E7, Restarted red |
| E14 | No run: stop, refuse and skip paths | bug class: SyncService.cs:374-411 | caught: via E1/E7/E8 |
| E15 | No run: the `retry = false` default | fix: SyncService.cs:479 | equivalent: backfill passes it explicitly |
### Findings
none
### Outside the change
none
### Done-when
- Three named new tests fail at Base and pass after — met: green re-run 24/0 at 70359c95 in my worktree;
  Base red is the claim's run at 5b8471f7 (3 named failures) and E1/E3 reproduce the same
  `windows.Count` failure mode; the brief records the red verified at 382d9ed
- SyncBackfillComponentTests total: 24, failed: 0 — met: `total: 24, failed: 0, succeeded: 24`, 1m 10s
- SyncStores / Sync / SyncNow green — met: 7/0, 89/0 (`Passed!`), 9/0
- BackfillWindowTests / SyncRunStoreCoolDownTests green — met: 8/0, 1/0
- GiveUp updated, retry row resume NULL — met: SyncBackfillComponentTests.cs:546 asserts `DBNull.Value`,
  passes in the 24/24; E5 shows it guards the retry->null line
- Doc fixes land — met: GARMIN.md:333-338, DATA-MODEL.md:253, SyncRunFinish.cs:17-20 and the
  SyncService.cs:375-378/:399 comments read in the diff; no stale SeedFileless refs
- Falsifier experiments (a)(b)(c) — met: E1 ((a) red), E4 ((b) red), E5 ((c) red), this round
- SPA brief: none — met: `git diff --stat` shows no ClientApp file, no baseline changes
- make check then make check-task green — pending: check-task is the implementer's gate after this GO;
  make check is claimed green, not re-run here
### Observations
- SyncRunStore.cs:205: the `WindowTo` pattern half can never fail — the rows query already filters
  `WindowTo != null` (and `WindowFrom != null`); a harmless total guard.
- The claim anticipated that brief (b)/(c) may not terminate as written; confirmed for both — the reds
  arrive as the 60 s completion-wait timeout, because the absence of cover is also what terminates the
  re-plan loop; the brief's clean-red predictions ("hrv three times", 6 rows) assumed a loop stop that
  never comes.
### Not reviewed
- A fresh red-at-Base run at 5b8471f7 (needs a BASE worktree with the new tests backported); the claim's
  Base output is specific and E1/E3 reproduce the same failure mode.
- make check and make check-task gates (the implementer runs check-task after this round).