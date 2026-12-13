# M6.31 — falsifier

## Round 1 — 0432ca55 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I restored `StrengthRoutineView.tsx` from BASE (817487e) in the main worktree and ran
`cd src/Autonomics/ClientApp && npx vitest run src/strength`; I expected the new case to fail while the
other 28 stayed green; that is exactly what happened: `× shows the timer duration when the moving time is 0`
with `Expected element to have text content: 0h 45m / Received: 0h 00m`, `Tests 1 failed | 28 passed (29)`.
I restored the file from HEAD (`git status --porcelain` clean afterwards) and re-ran:
`Tests 29 passed (29)`; I re-ran `make check`: `check: GREEN`.
### Findings
none
### Done-when
- New vitest case named `shows the timer duration when the moving time is 0`, right after the case at line 41,
  rendering `routine({ sessions: [session({ activityId: 5002, movingS: 0, durationS: 2700 })] })`, asserting the
  session row's second cell has text `0h 45m` and `within(rows[1]).queryByTitle(/^Timer/)` is null — met:
  `src/Autonomics/ClientApp/src/strength/StrengthRoutineView.test.tsx:55-62`, placed directly after the line-41
  case, assertions exactly as the brief specifies.
- Red proof with the component at Base — met: experiment above; the new case failed at Base (`0h 00m` received),
  every other case passed, and all 29 pass at HEAD.
- Narrow run green: `cd src/Autonomics/ClientApp && npx vitest run src/strength` — met:
  `Test Files 3 passed (3)`, `Tests 29 passed (29)` at HEAD.
- `make check` green; no visual baseline changes (stamp and `make check-task` follow after this GO) — met:
  `make check` re-run by me, `check: GREEN`; `git diff 817487e..HEAD --stat` shows only the two scoped files,
  no PNG, no fixture, no C#, no `wireContract.json`; the visual fixtures generate `movingS` 1450±100 and the
  test fixtures use 1470/null, so no rendered output can change; the claim reports `make visual` exit 0,
  72 passed, 20 skipped.
### Observations
none
### Not reviewed
`make visual` was not re-run (Playwright container, expensive); the diff makes a baseline change structurally
impossible (no PNG or fixture touched), and the implementer's claim reports it green.
