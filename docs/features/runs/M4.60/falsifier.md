# M4.60 — falsifier

## Round 1 — 9365e414 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated each line of the fix in my own worktree
(/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.60, detached at 9365e414): dropped the `n` cap,
shifted the call-site df to `n − 1`, replaced the incomplete-beta `a` parameter `d/2` with `d`,
put H4 back on `LoadAerobicHigh`, dropped the `/3600.0`, made `TrailingMean` accept partial windows,
dropped `sleepDurationHours` from `wireContract.json`, renamed the 3-week-mean label,
and dropped the empty-week ternaries; I expected every one to go red and all nine did
(3/26, 3/13, 6/26, 2/13, 1/8, 4/13, 1/85, 1/6, 1/13). I also recomputed all 13 committed golden p-values
with an independent Simpson integration of the t density in θ-space and got agreement to 1.2e-13.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | dropped `Math.Min(n, …)` in `EffectiveN` | fix: HypothesisStatistics.cs:219 | caught: HypothesisStatisticsTests 3/26 failed (the three `EffectiveNShouldNeverExceedN` rows) |
| E2 | call-site df `n − 2` → `n − 1` in `OlsNeweyWest` | fix: HypothesisStatistics.cs:129-130 | caught: HypothesisEngineTests 3/13 failed on the golden p values |
| E3 | incomplete-beta `a` parameter `d / 2.0` → `d`, which also moves the symmetry threshold | fix: HypothesisStatistics.cs:29, HypothesisStatistics.cs:280 | caught: HypothesisStatisticsTests 6/26 failed (closed forms and Ols p) |
| E4 | H4 predictor `LoadAerobicHigh3WeekMean` → `LoadAerobicHigh` | fix: HypothesisEngine.cs:28 | caught: HypothesisEngineTests 2/13 failed (definition row and H4 golden) |
| E5 | `seconds / 3600.0` → `seconds` in `SleepDurationHours` | fix: HypothesisWeeks.cs:53 | caught: HypothesisWeeksTests 1/8 failed (`BuildShouldAverageSleepDurationIntoHours`) |
| E6 | `TrailingMean` partial windows: `is null` becomes `continue` and the `hasAll` ternary a count ternary, `i` from 0 | fix: HypothesisEngine.cs:193, HypothesisEngine.cs:202 | caught: HypothesisEngineTests 4/13 failed (H4 n and golden move off 29) |
| E7 | removed `"sleepDurationHours"` from `wireContract.json` | fix: wireContract.json:15 | caught: wireContract.test.ts 1/85 failed |
| E8 | label `"3-week mean high aerobic load"` → `"high aerobic load"` | fix: labels.ts:14 | caught: labels.test.ts 1/6 failed on the composed statement |
| E9 | independent Python Simpson integration of the t density (θ-space, lgamma only, no continued fraction) for the 13 committed (t, df, p) triples: engine goldens H1/H2b/H4/H9a/H10/H10b, the OlsNeweyWest goldens, and the df 1/2/4/40 closed forms | gate: goldens honest | caught: all 13 reproduced to ≤1.2e-13 relative; two initial mismatches were my own mis-keyed rows (wrong df), corrected they match |
| E10 | `git grep -in 'LAG_SCAN_KEY\|HypothesisLagDto\|AerobicHighLagScan\|Erfc\|NormSf\|ScanLags\|MaxScanLag\|HypothesisLagScanRow\|LagToggle\|LagScanTable\|h4Open' -- src` | fix: contract cutover | caught: zero hits under `src/` (only historical briefs and the new docs prose), so the D1/D2 cutover left no stale reference |
| E11 | reason out removing `if (x >= 1.0) return 1.0` | fix: HypothesisStatistics.cs:274 | equivalent: reachable only at t = 0, where the flipped branch computes `Exp(0.5·log 0) = 0` and returns 1 − 0 = 1 anyway; NaN propagates on both paths |
| E12 | reason out removing `if (x <= 0.0) return 0.0` | fix: HypothesisStatistics.cs:269 | equivalent: `x = df / (df + t²)` is strictly positive for every finite t and df ≥ 1, so the branch is unreachable |
| E13 | reason out the Lentz `tiny = 1e-300` clamps and the `delta` convergence break | fix: HypothesisStatistics.cs:300, HypothesisStatistics.cs:313, HypothesisStatistics.cs:319, HypothesisStatistics.cs:328, HypothesisStatistics.cs:334, HypothesisStatistics.cs:342 | equivalent: with a ≥ 1/2, b = 1/2 and x < 1 the first denominator is `1 − (a+b)x/(a+1) > 0` and the recurrences stay away from 0; the clamps are unreachable defence and the break only stops an already-converged iteration |
| E14 | dropped the two `weeks.Count == 0 ? null : …` ternaries in the report constructor call | fix: HypothesisEngine.cs:91 | caught: HypothesisEngineTests 1/13 failed (the zero-week report throws instead of nulling the window) |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/hypotheses-desktop-light.png | old shot: H4 row "High aerobic load → VO2 max change", lag "best 6 of 1-10 wks", "Show the H4 lag scan" link; H2b "Sleep score → HRV last night"; H10 "Stress → sleep score". New: toggle and scan text gone, H4 "3-week mean high aerobic load → VO2 max change" at "1 wk later", H2b sleep duration → HRV, H10 stress → sleep duration; every n_eff ≤ n (8/12, 7/12, 7/11); labels sit under their own test key, values under the right headings | right: the removal and the three reworded statements are exactly the claim, chips are tints not fills |
| pages.spec.ts/hypotheses-desktop-dark.png | same content as desktop-light on the dark theme; old version carried the same toggle and scan text | right: same rows and labels as the light pair, theme-only difference |
| pages.spec.ts/hypotheses-mobile-light.png | old: H4 card lag "best 6 of 1-10 wks" plus the scan link; H2b/H10 sleep-score statements. New: cards show "1 wk later", sleep-duration and stress→sleep statements, field labels beside their values | right: card fields read label-then-value in order, no hover-only information |
| pages.spec.ts/hypotheses-mobile-dark.png | same as mobile-light on the dark theme; old version carried the toggle and scan text | right: identical rows to mobile-light, theme-only difference |
### Outside the change
none
### Done-when
- M4.60 effective n capped at n — met: E1 red (3/26) with the cap; XML docs in HypothesisStatistics.cs
  and HypothesisFit.cs updated in the diff; every golden n_eff ≤ n (H10b 40 on n 40).
- M4.60 Student t p-values, df n − 2 — met: 26/26 HypothesisStatisticsTests at HEAD in my worktree;
  E2 and E3 red; E9 reproduces the closed forms df 1/2/4/40 and both Ols p values to ≤1.2e-13.
- M4.61 H4 single pre-specified predictor — met: E4 and E6 red; golden H4 lag 1, n 29, window from the
  third week; `TrailingMean` requires all 3 weeks non-null (E6).
- M4.61 H10 and H2b with sleep duration — met: E5 red; golden H2b/H10 on sleep duration; D2 replace,
  BH family 14 unchanged in the goldens.
- Wire contract, goldens & docs — met: E7 and E8 red; ApiGoldenSnapshotTests 20/20 and
  HypothesesComponentTests 2/2; ANALYTICS.md §12 item 7, API.md and POC-PORTING.md §3a carry the
  departures (diff grep).
- Red-first tests — met: the new C# tests call the two-argument `TwoSidedP` and `SleepDurationHours`,
  neither of which exists at BASE, so they cannot compile there; `make check` recorded tests-fail-at-base
  green at every commit per the claim.
- Falsifier experiment — met: this round's E1-E6 cover the brief's three required variants (cap,
  normal-approximation revert, predictor swap).
- Visual `make visual` green — pending: the four changed baselines are judged pixel-wise right above;
  the container run is left to check-task.
- `make check` then `make check-task` green — pending: check-task runs after this GO; `make check`
  green at 9365e414 per the claim.
### Observations
none
### Not reviewed
`make visual` in the Playwright container and `make check-task` (post-GO by design);
`HypothesesPage.test.tsx` was not individually mutated — its pin is the removed `h4Open` prop,
which cannot compile against the new `HypothesesView` signature.
