# M6.108 — falsifier

## Round 1 — 0e725f3d (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.108):** GO
**TASK (M6.109):** GO
**TASK (M6.110):** GO
**Experiment:** I removed the cancellation catch and re-ran the stop test; I expected a faulted job; it went
red with OperationCanceledException. I dropped the `when` filter and the loop's stopping check; I expected a
test to discriminate; 26/26 stayed green both times — every OCE reaching the catch already implies stopping
is cancelled, and the pause's return covers the between-chunk stop. I neutralized the loop's four
early-return breaks together; 19/26 went red. I forced both log ternaries to "none"; the fault test went red
on the missing dates, and removing the rethrow is rejected by the build (CA1031). I halved the pacing delay,
dropped the provider's signal, and made the session pace without the TimeProvider; the pacing test went red
at the 1000 ms assertion and at the signal timeout. I off-by-one'd LeftOut; 6 window tests went red.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Removed cancellation catch, ran stop test | fix: SyncService.cs:423 | caught: stop test red — faulted job, OCE |
| E2 | Dropped the when filter, ran class | fix: SyncService.cs:423 | equivalent: 26/26 — OCE here implies stopping |
| E3 | Forced ternaries to none, ran fault test | fix: SyncService.cs:430 | caught: log said from none at chunk none |
| E4 | Session pacing delay without the TimeProvider | Done-when M6.109-4 | caught: pacing test red — signal timed out |
| E4b | Halved the session pacing delay | Done-when M6.109-1 | caught: requested was 500 ms, not 1000 ms |
| E5 | Provider stops signalling timers | fix: SignallingTimeProvider.cs:23 | caught: pacing test timed out on signal |
| E6 | LeftOut off-by-one, ran window tests | fix: SyncWindow.cs:52 | caught: 6 of 17 window tests red |
| E7 | Read the ResumeFrom call-site swap | fix: SyncService.cs:167-168 | equivalent: same expression, no branch |
| E8 | Dropped the loop's stopping check | fix: SyncService.cs:377 | equivalent: 26/26 — pause and catch cover it |
| E9 | Neutralized the refused-plan break | fix: SyncService.cs:384 | caught: class run 19/26 red (with E10-E12) |
| E10 | Neutralized the stop-at-pause break | fix: SyncService.cs:395 | caught: ScheduledStopDuringThePause red |
| E11 | Neutralized the refused-prelude break | fix: SyncService.cs:406 | caught: class run 19/26 red (with E9-E12) |
| E12 | Neutralized the skipped-prelude break | fix: SyncService.cs:411 | caught: both Skipped tests red |
| E13 | Removed the generic catch's rethrow | fix: SyncService.cs:427 | caught: build fails CA1031 — not removable |
| E14 | Read: the loop's exits into the defect | bug class: SyncService.cs:377-411 | caught: via E8-E13 |

### Findings
none

### Outside the change
SyncService.cs:370-373 — the first chunk's RunAsync and the first MarkChainAsync sit outside the new try: a
non-OCE fault from the first chunk's FinishRunAsync (SyncService.cs:526-530, rethrown) still faults the job
without the new Error log. Pre-existing (the base had no catch anywhere) and outside the brief's diagnosis
(SyncService.cs:375/:393/:397, all in the loop). Shown by: `sed -n '366,376p' src/Autonomics/Sync/SyncService.cs`.

### Done-when
M6.108:
- OCE while stopping ends the job stopped; other exceptions logged with the chunk — met: E1 (catch removed,
  stop test red) and E3 (log content pinned; the fault test is green at HEAD)
- Red-first tests (stop at pause end; store fault logged) — met: `--filter-class '*SyncBackfillComponentTests*'`
  exit 0, 26/26 at 0e725f3d in my worktree; red at base per the claim's make check ("2 new C# tests fail at
  BASE, 0 waived"); E1 reproduces the red by removing the fix
- Falsifier experiment: remove the cancellation catch — met: E1
- Class green and make check green — met: the class run above; make check green per the claim (not re-run)
- make check then make check-task — pending: check-task is the implementer's gate after this GO

M6.109:
- SignallingTimeProvider signals the due time; 1000 ms asserted; one advance; step loop gone — met: diff
  review; E4b reddens the assertion itself; `--filter-class '*GarminConnectClientTests*'` exit 0, 82/82
- Third-request poll waits on a signal — met: FirstTimerDue.WaitAsync replaces the poll loop (diff); E4, E5
- passes-at-base marked — met: the comment is present (diff); waived by make check per the claim
- Falsifier experiment: pacing wait without the timer — met: E4
- Class green and make check green — met: the class run above; make check green per the claim
- make check then make check-task — pending: check-task

M6.110:
- Static used by both sites; SyncWindowBounds gone; doc says "newest" — met: diff review (SyncWindow.cs:43,52;
  SyncService.cs:167-168; the file is deleted; the doc names the newest day left out)
- SyncService uses the static; no behaviour change; window tests green — met: E7 and E6 (off-by-one, 6 red);
  `--filter-class '*SyncWindowTests*'` exit 0, 17/17
- Falsifier experiment: off-by-one the helper — met: E6
- Component Sync green and make check green — met: `--filter-class '*Sync*'` exit 0, 142/142; make check
  green per the claim
- make check then make check-task — pending: check-task

### Observations
none

### Not reviewed
none
