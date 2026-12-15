# M4.3 — falsifier

## Round 1 — eb2f66b5 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated the brief's eight named experiments and the golden sign line in my scratch worktree; I
expected (a)-(g) to turn their named tests red and (h) to stay green; that is what happened, but two further
boundary mutants of my own — fitting at N=14, and the weight-loss flag at a zero week-diff — survive the whole
Analytics suite.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `==` → `!=` in the SignAsExpected comparison (HypothesisEngine.cs:122) | fix: HypothesisEngine.cs:122 | caught: RunShouldMatchThePocOnTheGoldenWeeks red (exit 2) |
| E2 | `MidpointRounding.ToEven` → `AwayFromZero` in EffectiveN (brief a) | Done-when: EffectiveNShouldRoundHalfToEven | caught: both midpoint cases red (6.5→7, 4.5→5) |
| E3 | Bartlett weight `(bw + 1)` → `bw` (brief b) | Done-when: RunShouldMatchThePocOnTheGoldenWeeks | caught: OlsNeweyWestShouldMatchThePoc plus golden, scan and constant-predictor red (4 tests) |
| E4 | H2 lag 1 → 0 in Definitions (brief c) | Done-when: RunShouldMatchThePocOnTheGoldenWeeks | caught: golden and DefinitionsShouldListTheFourteenPocTestsInOrder red (2) |
| E5 | Erfc series cutoff `ax < 1.5` → `ax < 30.0` (brief d) | Done-when: ErfcShouldMatchPython | caught: Erfc at 2.0, 5.0 and 10.97 plus TwoSidedP 15.5/40 and OLS red (6 tests) |
| E6 | drop the BH backward monotonicity pass (brief e) | Done-when: BenjaminiHochbergShouldEnforceMonotonicity | caught: red |
| E7 | empty-week Steps null → 0.0 (brief f) | Done-when: BuildShouldSumStepsAndLeaveThemNullWithoutAnyDay | caught: it and BuildShouldListEmptyWeeksBetweenData red (2) |
| E8 | remove the constant-predictor check (brief g) | Done-when: RunShouldReportAConstantPredictorInsteadOfFittingIt | caught: red |
| E9 | best lag `p < bestP` → `p <= bestP` (brief h) | Done-when: RunShouldScanAerobicHighLagsAndPickTheSmallestP | equivalent: stays green — the golden scan has no tie, so the tie-break is unobservable there, as the brief says |
| E10 | `n < MinimumN` → `n < MinimumN - 1`, so a 14-pair test is fitted | fix: HypothesisEngine.cs:245 | escaped: the whole Analytics suite passes with N=14 fitted |
| E11 | WeightLossWeek `< 0` → `<= 0`, a stable week counts as loss | fix: HypothesisEngine.cs:170 | escaped: the whole suite passes; no test data has a zero ΔWeightKg |
### Findings
1. The InsufficientData/fit boundary is pinned only at N=13 (H6a) and N=15 (H1); a test with exactly 14 kept pairs is
   fitted instead of reported insufficient, and nothing sees it — `dotnet test --project src/Autonomics.Analytics.Tests`
   passes with `n < MinimumN` mutated to `n < MinimumN - 1` (HypothesisEngine.cs:245); the brief says `N < 15` →
   InsufficientData. Smallest fix: one test with 14 dense weeks asserting every test reports N=14 InsufficientData
   (mirrors RunShouldAnswerInsufficientWithoutWeeks).
2. The weight-loss-week flag is pinned only on strictly moving weight; a zero week-diff (a stable scale week) counts as
   a weight-loss week under `<=` and nothing sees it — the whole suite passes with `< 0` mutated to `<= 0`
   (HypothesisEngine.cs:170); the brief says the flag is 1.0 only when ΔWeightKg < 0. Smallest fix: add a flat-weight
   week pair to the engine tests and pin H9a's fit, so a stable week keeps the flag at 0.0.
### Outside the change
none
### Done-when
- Statistics class green — met: `dotnet test --filter-class '*HypothesisStatisticsTests'` exit 0, passed +35/x0/?0.
- Weeks class green — met: same command for `*HypothesisWeeksTests`, exit 0, passed +7/x0/?0.
- Engine class green — met: same command for `*HypothesisEngineTests`, exit 0, passed +12/x0/?0.
- All three classes red at Base — met: `make check`'s tests-fail-at-base records "Autonomics.Analytics.Tests does not
  compile at BASE: its 24 new tests count as failing there"; the Hypotheses/ path does not exist at c5d31c7.
- Falsifier experiments (a)-(h) — met: (a)-(g) each turned the named test red in the scratch worktree; (h) stayed green
  on the tie-less golden, as the brief directs.
- SPA none — met: no ClientApp file in the diff; spa-types skipped.
- ANALYTICS.md §12 — met: inputs and weekly series, derived series, the 14-row table, the statistics formulas, BH and
  verdicts and the POC defects not carried are all present.
- make check then make check-task green — make check GREEN re-run at HEAD; check-task runs after this round by design.
### Observations
- The brief's prose "every fitted test has WindowEnd 2026-10-05" is false for H1: the POC and the golden test give
  2026-09-21. I hand-derived it — the last week with both Δlean ratio and Δvo2 max is week 37, 2026-01-05 + 259 days =
  2026-09-21. The claim discloses it and the test asserts the POC value.
- The EffectiveN floor of 3 and the VerdictOf thresholds are pinned by the brief's own theory data (case
  (3, 1/3, 1.0, 3); the six VerdictOf rows); read-verified, not mutated.
### Not reviewed
- make check-task (the implementer runs it after this round); the POC itself (golden provenance taken as claimed; the
  C# matches the brief's formulas line by line).

## Round 2 — 27d7ad65 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied both round-1 escapes in my scratch worktree at 27d7ad65 — `n < MinimumN` →
`n < MinimumN - 1` and `weightDiff.Value < 0` → `<= 0`, each followed by the whole Analytics project; I expected the
two new tests to go red and nothing else to move; that is what happened (1 failed/568 passed, exit 2 each), and both
pass unmutated after `git restore` (569/569, exit 0).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E12 | `n < MinimumN` → `n < MinimumN - 1` (HypothesisEngine.cs:245), then `dotnet test src/Autonomics.Analytics.Tests` | fix: HypothesisEngine.cs:245 | caught: RunShouldNotFitFourteenPairs red at the N=14 InsufficientData assertion (exit 2, 1 failed/568 passed); round 1's E10 escape closed |
| E13 | `weightDiff.Value < 0` → `<= 0` (HypothesisEngine.cs:170), then the same project run | fix: HypothesisEngine.cs:170 | caught: RunShouldNotCountAFlatWeekAsWeightLoss red (exit 2, 1 failed/568 passed); round 1's E11 escape closed |
### Findings
none
### Outside the change
none
### Done-when
- Statistics class green — met: unchanged since round 1; whole-project run at 27d7ad65 green (569/569).
- Weeks class green — met: same run.
- Engine class green — met: same run, now +2 tests, exit 0.
- All three classes red at Base — met: `make check` tests-fail-at-base INFO at HEAD (it counts new tests itself).
- Falsifier experiments (a)-(h) — met in round 1; escapes E10/E11 re-applied this round are now caught (E12, E13).
- SPA none — met: diff since eb2f66b5 touches no ClientApp file; spa-types INFO.
- ANALYTICS.md §12 — met: unchanged since round 1; only doc change is the registry rejection line.
- make check then make check-task green — make check GREEN re-run at 27d7ad65 (all gates ok); check-task runs
  after this round by design.
### Observations
none
### Not reviewed
- make check-task (the implementer runs it after this round), as in round 1.
