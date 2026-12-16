# M6.67 — falsifier

## Round 1 — f68ee638 (first pass)
**CODE:** GO
**Class:** ->
**TASK:** GO
**Experiment:** I reverted `StopAsync` to await only `CurrentRun` and removed the pause-break in my scratch worktree,
plus two further mutations of the flag and the gate accounting; each turned exactly the test that pins it red
(`guard.IsCompleted should be False but was True`, `OperationCanceledException`, `SemaphoreFullException`,
`duringPause should be of type SyncAlreadyRunning` x2), and the three Done-when test commands are green at HEAD
(17/17, 86/86, 7/7, exit 0). The flag-ordering and `_start`-ordering hunks have no deterministic test by design
(Decision 5); my CODE pass checked them and found the race closed and the ordering deadlock-free.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted `StopAsync` to await only `CurrentRun` | Done-when 1 | caught: shutdown test red; 16/17, exit 2 |
| E2 | Removed the pause `break` (BASE form) | Done-when 2 | caught: stop-at-pause test red; 16/17, exit 2 |
| E3 | Dropped `gateHeld = false;` (double release) | bug class: gate | caught: `SemaphoreFullException`; 16/17 |
| E4 | Removed `_backfillLive = true;` before `Task.Run` | Done-when 4 | caught: two 409 facts red; 15/17, exit 2 |
| E5 | CODE pass: flag ordering, `_start` writes | Done-when 4 | equivalent: review-only, Decision 5; both closed |

### Findings
none

### Outside the change
none

### Done-when
- SyncShutdownService awaits `CurrentRun` and the job task — met: green at HEAD (17/17); red under E1.
- `PauseAsync` returns `!stopping.IsCancellationRequested`; the chain breaks before `_gate.WaitAsync` — met:
  - green at HEAD; red under E2 (`OperationCanceledException`, the claimed BASE red); E3 pins the gate accounting.
- `RunGatedAsync` split; the chain reports whether the gate is held; the finally releases only when held — met:
  - code reads as described; E3 pins it (the double-release red).
- Flag and `_backfillNewest` set before `Task.Run`; flag cleared only in the job's finally — met: E4 pins the flag.
- The chain's `_running` writes take `_start` — met: review-only (Decision 5), confirmed closed:
  - flag+newest set under `_start` before `Task.Run`; the 409 check reads both under `_start`.
  - the finally's clear is a single store: a later `true` is set only after reading false — no clobber (coherence).
  - `MarkChainAsync` takes `_start`; `StartCoreAsync` never blocks on the gate under `_start` — no cycle.
- Three test commands green — met: re-ran at HEAD in my worktree: 17/17, 86/86, 7/7, all exit 0.
- Falsifier experiment (revert StopAsync / restore swallow-and-continue) — met: E1 and E2.
- `make check` then `make check-task` green — met by the claim (`make check` GREEN); not re-run here (expensive;
  `check-task` runs after this GO by design); its test substance re-run green above.

### Observations
- `SyncAlreadyRunning(_backfillNewest ?? throw …)` is now unreachable: flag and newest are set together under
  `_start` and only the flag clears; the defensive throw is harmless.
- `StopAsync` reads the two fields once at entry; a run started after that read is not awaited — same class as the
  pre-existing `CurrentRun` behaviour.
- The `BackfillJob` task is never cleared; awaiting a finished task is harmless, as the claim says.

### Not reviewed
- `make check` as a whole (format/lint/full-suite) — the claim states GREEN; I re-ran its three sync test commands.
- The SPA projects (untouched by the diff).