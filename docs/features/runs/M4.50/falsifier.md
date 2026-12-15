# M4.50 — falsifier

## Round 1 — 3506d5a8 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated each load-bearing line the brief's six experiments and the watch-day rule name (WokeOn's
true-when-parsed, the `gmt <= now` half, `CurrentDay` in `Plan`, the `Probe` assignment, the ahead `RunDayAsync(probe)`,
the probe `FailCall`, the watch-day computation); I expected each mutation to turn its named test red; every mutation
did, the nine affected component tests and the 20 + 9 unit tests are green at HEAD, and the six sibling sync test
classes plus the whole 288-test unit project stay green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `WokeOn` returns true whenever `dailySleepDTO` parses (tautology, parameters kept used for the analyzers) | Done-when 2 (`SleepProbe.WokeOn`) | caught: `ProbeShouldNotFetchWhileAtHomeAsync` red, 21 probe-day requests vs expected `["daily sleep 2026-12-10"]` |
| E2 | drop the `gmt <= now` half of `WokeOn` | Done-when 2 (`SleepProbe.WokeOn`) | caught: `WokeOnShouldBeFalseWhenTheWakeInstantIsAfterNow` red |
| E3 | `Plan` keeps `To = today` (ignores `CurrentDay`) | Done-when 1 (`SyncWindow.Plan`) | caught: `PlanShouldEndOnTheWatchDayWhenTheRawTableHoldsIt` and `PlanShouldBeShortFromTheWatchDay` red; the component `window_to` assertion stays green (the second run advances a full day, so today catches up to the stored watch day) |
| E4 | `Plan` never sets `Probe` (null always) | Done-when 1 (`SyncWindow.Plan`) | caught: `ProbeShouldFetchTheDayTheWatchWokeOnAsync` red, `DailyUpserts` 160 → 140 |
| E5 | ahead path skips `RunDayAsync(probe)` but adds the day to `DailyDays` | Done-when 3 (`SyncRunner` probe) | caught: `ProbeShouldFetchTheDayTheWatchWokeOnAsync` red at `DailyUpserts` 160 → 140 (nothing stored to project; the brief's `daily_wellness` assertion is downstream of the first red one) |
| E6 | a failed probe is swallowed (no `FailCall`) | Done-when 3 (`SyncRunner` probe) | caught: `FailedStepsShouldStopAtTwoHundredAsync` red on the `failed_steps` query (401 → 400 shape) |
| E7 | `watchDay` shifted one day (`UtcDateTime.AddDays(-1)`) | Done-when 2 (`SleepProbe.WokeOn`) | caught: `WokeOnShouldBeTrueWhenTheWatchDayIsTheProbeDayAndTheWakeInstantHasPassed` red |
### Findings
none
### Outside the change
none
### Done-when
- SyncWindow fourth member + Plan semantics — met: `*PlanShould*` 20/0 in the worktree; E3 and E4 prove `CurrentDay`
  and `Probe` sensitive; `BackfillWindow.Plan` keeps the 3-argument construction (no `Probe` in that file).
- `SleepProbe.WokeOn` rule — met: `*WokeOnShouldBe*` 9/0; E1, E2, E7 prove the true case, the `gmt <= now` half and
  the watch-day computation sensitive; the brief's sample values (1796544162000 / 1796572962000) and the five false
  cases are all present.
- SyncRunner probe + `RunDayAsync` extraction — met: the nine affected component tests each 1/0 at HEAD; E4, E5, E6
  prove the probe request, the ahead fetch and the probe `FailCall` sensitive; counts shape unchanged
  (`SyncRunsComponentTests` 9/0).
- SyncWindowTests updates + three new tests — met: 11 full-record assertions gained `Probe`, the three new tests are
  present, 20/0 green.
- SyncComponentTests two new + seven updated — met: all nine green; the seven updated match the brief's list exactly
  (SecondRun, ConsecutiveServerErrors, RejectedBetween, FetchedAnswer, NoDataAnswer, OutageStop, FailedSteps).
- Falsifier experiments — met: this round, E1–E6 all caught (E7 extra).
- SPA none — met: `git diff 999eb147..HEAD --stat` shows no SPA, wire or DTO file; no PNG anywhere.
- Docs GARMIN.md §4 — met: Window bullet (To = CurrentDay, short `[To-1, To]`, full counts back from To, Probe), new
  Probe bullet (rule, not stored, failure and outage rules, cost 156/51/21/0), Pacing 155/50 → 156/51.
- make check / make check-task + report — pending by design: the workflow runs check-task and the report after this
  GO (the run dir is empty, as on M4.48/M4.49); the claim quotes `make check` tests-fail-at-base (12 new C# tests
  fail at BASE, 0 waived) and the report's substance (the seven updated tests, the behaviour change) is in the claim
  and the diff.
### Observations
- The brief's experiment 3 names the component second-run `window_to` assertion, which is insensitive to `To = today`
  (E3 stays green there); the clause is covered by the two SyncWindowTests, which turn red instead (E3).
- `WokeOn` does not catch `ArgumentNullException` for a null payload (`JsonDocument.Parse(null)` throws it); not
  reachable from `SyncRunner`, where the value is the response body string.
### Not reviewed
The `make check` / `make check-task` gate runs themselves (the implementer's, after this GO) and the red-first BASE
run behind `tests-fail-at-base`; BASE's `Plan` provably ends `To = today` and BASE carries no probe code, so the
falsified condition does not hold and the task is real.
