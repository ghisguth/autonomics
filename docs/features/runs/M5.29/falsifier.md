# M5.29 — falsifier

## Round 1 — ba9d7ab0 (first pass)
**CODE:** GO
**TASK:** GO
**Experiment:** I put `PrepareAsync` with its checks back before the pause in the chain loop and test (a) went
red on `runningSeen`; I nulled `_backfillNewest` at a non-backfill run's start and test (c) went red; I dropped
`finished = skipped` and test (b) went red on `finished.Status`; I removed the pre-pause refused-plan break and a
scratch probe, green at HEAD, went red on a timeout; the three new tests on BASE production failed as claimed.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | PrepareAsync back before the pause | Done-when 1-2 `SyncService.cs:275` | caught: test (a) red `runningSeen` |
| E2 | Null `_backfillNewest` at non-backfill start | Done-when 3 `SyncService.cs:150` | caught: test (c) red |
| E3 | Drop `finished = skipped;` | Done-when 2 `SyncService.cs:300` | caught: test (b) red on `finished.Status` |
| E4 | Remove pre-pause refused break; probe | bug class: SyncService.cs | caught: green at HEAD, red mutated |
| E5 | BASE production, HEAD's test file, three new tests | Done-when 4 | caught: all three red as claimed |
### Findings
none
### Outside the change
none
### Done-when
- Pre-pause plan writes nothing, `Refused` breaks — met: code read (`PlanChunkAsync` writes nothing; break
  precedes the gate release) + E4 probe green at HEAD
- Post-pause `PrepareAsync`; `Refused`/`Skipped` break with finished = skipped — met: E3 shows test (b) pins it
- `_backfillNewest` answers the 409 — met: E2 red proof; test (c) green at HEAD
- Three red-first tests fail at Base, green at HEAD — met: E5 (three reds at BASE) and 15/15 at HEAD
- `'*SyncBackfillComponentTests'` green — met: 15/15 re-run at HEAD
- `'*SyncNowComponentTests'` and `'*SyncComponentTests'` green — met: 8/8 and 80/80 re-run at HEAD
- GARMIN.md section 4 — met: "The pause runs nothing: no backfill row exists during it, and the cool-down and
  auth checks and the next run's row all follow the pause"
- Falsifier experiment — met: E1 (PrepareAsync before pause → (a) red) and E2 (clear `_backfillNewest` → (c) red)
- `make check` then `make check-task` green — not re-run here: `check-task` is the implementer's gate after my
  GO; `make check` claimed green with `tests-fail-at-base: 3`
### Observations
- During a chained chunk's run window the 409 names the previous finished run (`_backfillNewest` updates after
  `RunAsync`); base named the running run via `_running`. The brief's clause (never a scheduled sync's, pause
  included) holds and no test pins that window at base or HEAD.
- The trap "no pause when no chunk is left" is kept in code but unobservable by shipped tests (the chain test
  uses pause 0); only a pause>0 + refused-plan test would catch its loss (E4).
- `docs/architecture/GARMIN.md`: the edit leaves a dangling line "The job shares the" on its own line
  (formatting only).
### Not reviewed
`make check` / `make check-task` (gates, run by the implementer); unit and E2E projects outside the three
component-test classes.
