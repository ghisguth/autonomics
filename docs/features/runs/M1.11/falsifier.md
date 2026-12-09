# M1.11 — falsifier

## Round 1 — 1790240 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify` (analyzers off), I applied 13
single-line mutations of my own choosing, ones the implementer did not list, and ran the owning suite after each. 12
went red: null cell read as 0, the HRV status rule gated on the baseline, POOR dropped from the low statuses,
`lowStatusDays` 0 instead of null, `sleepAverageDays` capped at 365 instead of `baselineDays`, `hrvSdMultiplier` lower
bound removed, the service using default settings instead of the stored ones, `ThrottleVerdict` without its string
converter, and the read window cut to `from - 7`. One survived: in `ReadinessThrottle.Floor`, changing
`(!falling || value < previous)` to `(!falling || !(value >= previous))` makes a missing `previousValue` count as
falling. All 352 analytics tests still pass. I also neutered the year-bound check in `ThrottleController.CheckSupported`
(`if (false)`), and all 13 throttle component tests still pass.
### Findings
1. The brief's rule "no `previousValue` = not falling" (Rules, Readiness; ANALYTICS.md §8 says it too) has no test. The
   mutation above survives `dotnet test --project src/Autonomics.Analytics.Tests` (352/352). The case is reachable: the
   baseline has its 21+ values, D has a readiness value, and D-1..D-3 have none. The code is right; the proof is
   missing. Smallest fix: one `ReadinessThrottleTests` fact with readiness only on D inside the 3-day windows and the
   value below the floor. Assert `PreviousValue` null and verdict `Clear`.
### Done-when
- ReadinessThrottleTests boundaries — met. `dotnet test --project src/Autonomics.Analytics.Tests` gives 352/352. Each
  listed boundary has a fact (HRV 25 vs 24, status 2 vs 3, sleep alone, sleep + readiness, rising readiness, unknown,
  noData 5 vs 6, the p20 linear percentile, the SD multiplier, a range with gaps), and the mutations confirm they bite.
  The no-previous gap is Finding 1.
- ThrottleComponentTests — met. Throttle + Settings classes give 77/77 here. They cover the enum strings, LA today
  (`2026-03-11T05:00Z` gives 2026-03-10), the 400s with field keys, 503 via `WithoutDatabase()` and a stored setting
  flipping the verdict. That the suite fails at Base (404) is the implementer's claim; I did not re-run it at Base.
- SettingsComponentTests defaults + Defective cases — met. Every new 400 rule has a case at each bound, plus accept
  cases at the bounds. The compound baselineDays case was isolated in a183ca5.
- Backtest (September green 29/30, October red 23/31) and the November counts per half and per trigger — taken from
  the claim, not re-run (`make dev-server` against the local DB is outside my cheap-command budget). The numbers are
  internally consistent: month totals match the day counts, and the targets are met with no default changed.
- Report counts only — the claim quotes counts only; the report is not written yet.
- `make check`/`make check-task` — claim says `make check` GREEN. `check-task` runs after this round. Also re-run here:
  `src/Autonomics.Tests` 27/27, vitest 43/43, and `git status` stayed clean after the test runs.
### Observations
- The year bounds 1900..2200 on the throttle dates (behaviour change 3, outside the brief) have no test. Neutering
  them leaves all 13 throttle component tests green. The `from=2000-01-01` case is rejected by DateRange's span check,
  not by the year bound, so the claim's "caught through the year-bound check" is inaccurate. Not blocking, because it
  is outside the brief.
- The `ThrottleService` comment says the previous-day average needs `from - baselineDays`. It does not: the baseline
  of `from` reaches `from - 59` and the previous readiness window `from - 3`. The read matches the brief's
  `[from − baselineDays, to]`, so this is harmless.
- The worktree builds only under its `/private/tmp` path: under `/tmp` the project graph restores twice and
  Testcontainers is not copied. This is a tooling note, not a code defect.
### Not reviewed
I did not run the backtest via dev-server or the Base-failing run of ThrottleComponentTests. I did not do a line-level
review of the `wireContract.test.ts` refactor (vitest is green).

## Round 2 — 86a8fcd (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree at 86a8fcd, I re-applied the surviving Round 1 mutation in `ReadinessThrottle.Floor`
(`(!falling || value < previous)` changed to `(!falling || !(value >= previous))`). I expected the new fact
`ReadinessWithoutAPreviousAverageShouldNotCountAsFalling` to go red, and it did (353 total, 1 failed). I also re-applied
the year-bound neutering in `ThrottleController.CheckSupported` (`if (false)`). I expected the new 400 cases to go red,
and all 4 did (17 total, 4 failed). Unmutated, the analytics tests pass 353/353 and the Throttle + Settings component
tests pass 81/81.
### Findings
none
### Done-when
- ReadinessThrottleTests — met: 353/353, and the no-previous rule is now pinned (Round 1 Finding 1 is closed).
- ThrottleComponentTests / SettingsComponentTests — met: 81/81 (77 + 4 new year-bound cases).
- Backtest, November counts, report counts only, `make check`/`make check-task` — unchanged since Round 1. No
  production logic changed (only a comment in `ThrottleService.cs`). `check-task` still runs after this round.
### Observations
The `ThrottleService` comment is now accurate. The main tree's `git status` is clean apart from this verdict file.
### Not reviewed
Same as Round 1: the backtest via dev-server and the Base-failing run.
