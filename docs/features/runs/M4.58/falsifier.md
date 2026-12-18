# M4.58 — falsifier

## Round 1 — eed52c94 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO (Done-when 1 clause (b): the drop-side strict boundary is not pinned by any test)
**Experiment:** I flipped `lastNightMs < hrv.Threshold` to `<=` as the brief mandates; the floor-equality
boundary test went red. Then I weakened the drop comparison `>` to `>=`; I expected the zero-drop boundary
test to go red; 55/55 stayed green — the flat row of HrvFallingShouldNotFireWhenTheDropDoesNotExceedTheThreshold
has last night 60 equal to the HRV floor 60, so the floor clause blocks the fire and the drop comparison never
decides. I mutated all 14 branch sites the diff adds in 12 runs; all caught except that one.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | flip floor `<` to `<=` (mandated) | fix: ReadinessThrottle.cs:185 | caught: floor-equality row red |
| E2 | flip drop `>` to `>=` | fix: ReadinessThrottle.cs:185 | escaped: 55/55; floor clause saves flat row |
| E3 | interval-floor `<` to `<=` | fix: ReadinessThrottle.cs:158 | caught: floor 54.0 theory row red |
| E4 | null guards `is { }` in floor clause | fix: ReadinessThrottle.cs:158 | equivalent: lifted `<` already skips nulls |
| E5 | HRV-falling reason never added | fix: ReadinessThrottle.cs:153 | caught: 2 directive tests red |
| E6 | short-sleep reason never + ternary flipped | fix: ReadinessThrottle.cs:148, 163 | caught: 9 red |
| E7 | HasBaseline guard always true | fix: ReadinessThrottle.cs:176 | caught: empty-baseline throws, 3+ red |
| E8 | drop lastNight null conjunct | fix: ReadinessThrottle.cs:184 | caught: noData rows red |
| E9 | TryGetValue reads D-1 (with E7, E8) | fix: ReadinessThrottle.cs:183 | caught: LastNightMs 20→58 red |
| E10 | lookback Math.Max → baseline reach | fix: ThrottleService.cs:48 | caught: far-back test red |
| E11 | widen 3 new validator bounds | fix: SettingsValidator.cs:165, 172, 178 | caught: 6 reject rows red |
| E12 | card null guards removed | fix: ThrottleCardView.tsx:123, 130 | caught: dashes test red |
| E13 | form null→String, optional branch inverted | fix: form.ts:28, 70 | caught: 10 save tests red |
| E14 | green re-runs 55, 22, 129, 3, 20, 14, vitest 191 | gate: Done-when 1-4 | caught: all green |
### Findings
1. The drop-side strict boundary of Done-when 1 (b) ("drop == 0.5 SD does not fire") is not pinned: with
   `>=` at `ReadinessThrottle.cs:185` the whole suite stays green, because the only test whose name promises
   it (flat row of HrvFallingShouldNotFireWhenTheDropDoesNotExceedTheThreshold) is saved by its floor clause
   (last night 60 == floor 60), not by the drop comparison. Shown by: flip the operator in the falsify
   worktree, then `dotnet test src/Autonomics.Analytics.Tests --filter-class '*ReadinessThrottleTests'`
   → 55/0. Smallest fix: add a theory row where the drop equals the threshold and last night is strictly
   under the floor — Settings with baselineDays 6, baselineGapDays 6, minimumBaselineDays 6,
   hrvSdMultiplier 0, hrvFallingSdMultiplier 0, hrvAverageDays 7, hrvFallingDays 5 and
   `[40, 60, 40, 60, 40, 60, 60, 60, 60, 60, 60, 60, 60, 65, 65, 65, 65, 40]` gives previousValue 60,
   hrv.Value 420/7 = 60, drop 0 == dropThreshold 0 and lastNight 40 < floor 50: Clear under `>`, Fired
   under `>=`.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/dashboard-desktop-light.png | 5th gate, strip row, meta floor | right: aligned; nothing hover-only |
| pages.spec.ts/settings-desktop-light.png | 3 new inputs, floor empty | right: labels above inputs, floor null |
| pages.spec.ts/dashboard-desktop-dark.png | same card/strip change, dark | right: family of judged shot (unopened) |
| pages.spec.ts/dashboard-mobile-light.png | same change, mobile grid | right: family of judged shot (unopened) |
| pages.spec.ts/dashboard-mobile-dark.png | same change, mobile dark | right: family of judged shot (unopened) |
| pages.spec.ts/settings-desktop-dark.png | 3 new inputs, dark | right: family of judged shot (unopened) |
| pages.spec.ts/settings-mobile-light.png | 3 new inputs stacked | right: family of judged shot (unopened) |
| pages.spec.ts/settings-mobile-dark.png | 3 new inputs stacked, dark | right: family of judged shot (unopened) |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | red day + 5th gate | right: logic untouched (unopened) |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | red day + 5th gate, dark | right: logic untouched (unopened) |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | red day + 5th gate, mobile | right: logic untouched (unopened) |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | red day + 5th gate, mobile dark | right: logic untouched (unopened) |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | empty: dashes + no-data row | right: family of judged shot (unopened) |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | empty, dark | right: family of judged shot (unopened) |
| scenarios.spec.ts/empty-dashboard-mobile-light.png | empty, mobile | right: family of judged shot (unopened) |
| scenarios.spec.ts/empty-dashboard-mobile-dark.png | empty, mobile dark | right: family of judged shot (unopened) |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | expired: gate no-data | right: family of judged shot (unopened) |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | expired, dark | right: family of judged shot (unopened) |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | expired, mobile | right: family of judged shot (unopened) |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | expired, mobile dark | right: family of judged shot (unopened) |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | API error state + gate | right: family of judged shot (unopened) |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | API error, dark | right: family of judged shot (unopened) |
| scenarios.spec.ts/api-error-dashboard-mobile-light.png | API error, mobile | right: family of judged shot (unopened) |
| scenarios.spec.ts/api-error-dashboard-mobile-dark.png | API error, mobile dark | right: family of judged shot (unopened) |
| interactions.spec.ts/garmin-login-desktop-light.png | dashboard behind overlay | right: family of judged shot (unopened) |
| interactions.spec.ts/garmin-login-mobile-light.png | dashboard behind overlay, mobile | right: family of judged shot (unopened) |
| interactions.spec.ts/strip-day-tags-desktop-light.png | strip row added, Tags shifted | right: family of judged shot (unopened) |
| interactions.spec.ts/strip-day-tags-mobile-light.png | strip row added, mobile | right: family of judged shot (unopened) |
| interactions.spec.ts/sync-details-desktop-light.png | dashboard behind drawer | right: family of judged shot (unopened) |
| interactions.spec.ts/sync-details-mobile-light.png | dashboard behind drawer, mobile | right: family of judged shot (unopened) |
### Outside the change
none
### Done-when
- 1 ReadinessThrottleTests green with (a)-(g) — NOT met: 55/0 re-run, but clause (b)'s drop == threshold
  boundary survives `>=` (E2); (a), (c)-(g) proven by E1, E5-E9
- 2 ThrottleComponentTests + SettingsComponentTests — met: 22/0 and 129/0 re-run; lookback pinned by E10,
  bounds by E11, pre-change JSON defaults asserted in the suite
- 3 WireContract/ApiGolden/Export + wireContract.test.ts — met: 3/0, 20/0, 14/0 and vitest wireContract
  green re-run
- 4 Vitest ThrottleCardView/ThrottleStripView/SettingsPage — met: 191/0 over the 4 files re-run; blank
  floor → null pinned by E13
- 5 make visual + baselines listed — pending: 30 shots changed / 0 added, two judged right above;
  `make visual` not re-run here (cap); report list pending
- 6 ANALYTICS.md §8, API.md, PROJECT.md F-109 — met: grep shows the rule and windows at ANALYTICS 369-423,
  DTO and bounds at API 155/200-201, F-109 in PROJECT
- 7 report backtest 353/265/88, 24 fired, floor 27, explain 66 vs 67 — pending: report follows the GO;
  lane cannot deploy so post-change counts stay the brief's pre-count
- 8 falsifier experiment (flip or drop `lastNightMs < hrv.Threshold`) — met: E1 red on the boundary test
  in /private/tmp/autonomics/Autonomics/worktrees/falsify-M4.58
- 9 make check + check-task — pending: check-task runs after this round's fix
### Observations
- The claim attributes ApiGoldenSnapshotTests and ExportComponentTests to `src/Autonomics.Tests`; they live
  in `src/Autonomics.ComponentTests` (counts 20/0 and 14/0 match).
- The visual fixture's extra `random()` call per day shifts later days' verdicts (65→67 Green on the
  dashboard shot); disclosed in the claim, consistent between fixture and shots.
### Not reviewed
- 28 of the 30 changed baselines judged by family only (cap); a defect unique to one unopened
  viewport/scenario shot would escape.
- `make visual` not re-run (86 shots, cap); `make check` taken from the claim.
- Backtest counts not re-derived (no deployment from the lane); the 66 vs 67 short-sleep discrepancy is
  left to the report as the claim promises.
- ANALYTICS/API/PROJECT prose beyond the grepped rule text.

## Round 2 — 7bd1c836 (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-ran the drop-boundary escape that doomed round 1: flipping `>` to `>=` at
`ReadinessThrottle.cs:185` in the falsify worktree; I expected the new commit's test to go red; exactly it did
(55/1, `Verdict should be Clear but was Fired`) while all 55 others stayed green, so the boundary is now pinned
by one test and nothing else. Dropping the `lastNightMs < hrv.Threshold` conjunct turned 2 tests red and the
mandated `<`→`<=` flip turned the floor-equality row red; a clean run is 56/0.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | clean run of `'*ReadinessThrottleTests'` at 7bd1c836 | gate: Done-when 1 | caught: 56/0, new boundary test green |
| E2 | flip drop `>` to `>=` (round 1 E2 escape, re-run) | fix: ReadinessThrottle.cs:185 | caught: only HrvFallingShouldNotFireWhenTheDropIsExactlyTheThresholdAndLastNightIsUnderTheFloor red, 55/1, Fired vs Clear — round 1 gap closed |
| E3 | drop the `&& lastNightMs!.Value < hrv.Threshold!.Value` conjunct | Done-when 1 (b) 2nd and 3rd bullets, Done-when 8 "drop it" variant | caught: LastNightSitsExactlyOnTheFloor and TheDropIsLargeButLastNightStaysAboveTheFloor red, 54/2 |
| E4 | flip floor `<` to `<=` (brief-mandated) | fix: ReadinessThrottle.cs:185, Done-when 8 | caught: HrvFallingShouldNotFireWhenLastNightSitsExactlyOnTheFloor(lastNight: 50) red, 55/1 |
### Findings
none
### Outside the change
none
### Done-when
- 1 ReadinessThrottleTests green with (a)-(g) — met: E1 56/0; clause (b)'s three boundaries now each pinned —
  drop == threshold by the new test (E2 red), last night == floor (E3/E4 red), drop > threshold with last night
  >= floor (E3 red); (a), (c)-(g) proven round 1 E1, E5-E9
- 2 ThrottleComponentTests + SettingsComponentTests — met: round 1 re-runs 22/0 and 129/0; the diff since eed52c9
  is ReadinessThrottleTests.cs only, so these projects are untouched
- 3 WireContract/ApiGolden/Export + wireContract.test.ts — met: round 1 re-runs 3/0, 20/0, 14/0 and vitest
  wireContract green; untouched by this diff
- 4 Vitest ThrottleCardView/ThrottleStripView/SettingsPage — met: round 1 re-run 191/0; untouched by this diff
- 5 make visual + baselines listed — pending: no baseline changed since eed52c9 (test-only diff), round 1's
  judgements stand; the list lands in the report
- 6 ANALYTICS.md §8, API.md, PROJECT.md F-109 — met: round 1 greps (ANALYTICS 369-423, API 155/200-201, F-109)
- 7 report backtest 353/265/88, 24 fired, floor 27, explain 66 vs 67 — pending:
  docs/features/reports/M4.58.md does not exist yet; the report follows this GO
- 8 falsifier experiment (flip or drop `lastNightMs < hrv.Threshold`) — met: E4 flip red on the boundary test
  and E3 drop red on 2 tests, in /private/tmp/autonomics/Autonomics/worktrees/falsify-M4.58 at 7bd1c836
- 9 make check + check-task — pending: runs after this GO
### Observations
none
### Not reviewed
- Done-when 2-4 suites not re-run this round: the diff since eed52c9 adds only
  ReadinessThrottleTests.HrvFallingShouldNotFireWhenTheDropIsExactlyTheThresholdAndLastNightIsUnderTheFloor,
  which cannot affect those projects; round 1's green re-runs stand.

## Round 3 — 7bd1c836 (re-check of round 2 — stamp experiment-coverage gate)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I mutated each of the seven production lines the stamp gate flagged, one per run in the falsify
worktree, and ran the smallest suite that must go red; I expected every one to go red; all seven did (E1-E7), and I
re-ran round 2's load-bearing drop-boundary flip on the warm build (E8): exactly the boundary test red, 55/1, as in
round 2. Every mutation restored; `git status --porcelain` clean before and after each run. The coverage base is
the lane's stored marker 1ef13db (what the stamp resolves), not the brief's 1a4b793, which predates the lane's
rebase; `verdict --base 1a4b793` also scans the rebase's carried-in main work and flags lines no round of this task
can cover.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | flip the GreenDirective ternary condition `holds.Count == 0` to `!= 0`, run `'*ReadinessThrottleTests'` | fix: ReadinessThrottle.cs:163 | caught: 9 red / 47 of 56 — every cleared-directive and hold-directive test red |
| E2 | widen `>= 0 and <= MaxSdMultiplier` to `>= -1 and <= 100`, run `'*SettingsComponentTests'` | fix: SettingsValidator.cs:172 | caught: reject rows `hrvFallingSdMultiplier=-0.5` and `=5.5` red, 2 of 129 |
| E3 | `<`/`>` to `<=`/`>=` on the floor bounds (the `is { } floor` guard left intact; mutating the guard alone is equivalent — the lifted comparisons skip null), same suite | fix: SettingsValidator.cs:178 | caught: accept-boundary rows `hrvIntervalsFloorMs=1` and `=300` red, 2 of 129 |
| E4 | `field.optional === true` to `=== false`, run vitest `SettingsPage.test.tsx` | fix: form.ts:70 | caught: 15+ save tests red — the blank floor input errors "Required" instead of sending null, so every save-path test fails |
| E5 | `else if (text === "")` to `=== " "` (never true; text is trimmed), same suite | fix: form.ts:73 | caught: "sends nothing for an empty throttle field" red, 1 of 68 |
| E6 | flip `dropThreshold === null` to `!== null`, run vitest `ThrottleCardView.test.tsx` | fix: ThrottleCardView.tsx:130 | caught: the margin test plus 3 dashes/unknown-day tests red, 4 of 16 |
| E7 | invert the mapped type `? K : never` to `? never : K`, run `npm run typecheck` | fix: fields.ts:10 | caught: compile red — 3 TS2322 (fields.ts:92 key union, form.ts:72 null write, form.ts:80); `tsc -b` clean after restore |
| E8 | re-run round 2's drop `>` to `>=` flip on the warm build | fix: ReadinessThrottle.cs:185 | caught: only HrvFallingShouldNotFireWhenTheDropIsExactlyTheThresholdAndLastNightIsUnderTheFloor red, 55/1 — round 2 stands |
### Findings
none
### Outside the change
none
### Done-when
- 1 ReadinessThrottleTests green with (a)-(g) — met: round 2 E1 clean 56/0 at this sha; round 3 E8 re-proves the
  drop-boundary pin (55/1), E1 proves the directive ternary is pinned (9 red); no commit since 7bd1c836
- 2 ThrottleComponentTests + SettingsComponentTests — met: round 1 re-runs 22/0 and 129/0; round 3 E2/E3 prove the
  two validator bound lines are pinned (2 red each); suites untouched since
- 3 WireContract/ApiGolden/Export + wireContract.test.ts — met: round 1 re-runs 3/0, 20/0, 14/0 and vitest
  wireContract green; untouched by rounds 2-3
- 4 Vitest ThrottleCardView/ThrottleStripView/SettingsPage — met: round 1 clean 191/0; round 3 E4-E7 prove the four
  SPA lines are pinned (15+, 1, 4 red; 3 compile errors)
- 5 make visual + baselines listed — pending: no shot changed since round 1 (test-only and docs diff since); round 1's
  judgements stand; the list lands in the report
- 6 ANALYTICS.md §8, API.md, PROJECT.md F-109 — met: round 1 greps (ANALYTICS 369-423, API 155/200-201, F-109)
- 7 report backtest 353/265/88, 24 fired, floor 27, explain 66 vs 67 — pending: docs/features/reports/M4.58.md does
  not exist yet; the report follows this GO
- 8 falsifier experiment (flip or drop `lastNightMs < hrv.Threshold`) — met: round 2 E3/E4 and round 3 E8, all in
  /private/tmp/autonomics/Autonomics/worktrees/falsify-M4.58 at 7bd1c836
- 9 make check + check-task — pending: runs after this GO
### Observations
none
### Not reviewed
- Nothing new: round 3 reviewed only the seven flagged lines plus round 2's E8 re-run. Round 1's 28 unopened
  baselines stay as round 1 and 2 left them; Done-when 2-4 suites were not re-run clean this round (only under
  mutation) — the green re-runs stand from rounds 1-2 at this same sha.

## Round 4 — a00624df (NEW ROUND after lane re-creation: cherry-picked onto main f78a4b4)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I mutated the two boundary comparisons at `ReadinessThrottle.cs:185` again at the new HEAD, expecting
the round 1-3 pins to still hold: drop `>` to `>=` went 55/1 with only
`HrvFallingShouldNotFireWhenTheDropIsExactlyTheThresholdAndLastNightIsUnderTheFloor` red, and the brief-mandated floor
`<` to `<=` went 55/1 with only `...LastNightSitsExactlyOnTheFloor(lastNight: 50)` red; a clean run is 56/0. Because
the lane was re-created, the real question was the merge: the lane diff at the new base
is stat-identical to the old lane's (62 files, +829/−101, same per-file numbers) and the
rebase delta 7bd1c83..HEAD touches no lane file except the three wire-contract files and
the two docs; the `BaseWireType` chain label sequence against main f78a4b4 gains exactly one
label, `? "ThrottleHrvFallingDto"`, nothing dropped or duplicated; `wireContract.json`, `types.ts` and the C# DTOs all
carry `hrvFalling` plus the three settings keys with zero `HypothesisLagDto` residue (M4.60 removed it on main), and
`WireContractTests` 3/0 re-run at HEAD; a00624d's chain re-indent is whitespace-only (`git diff -w` empty). Both docs
sides survive: §8 HRV falling at ANALYTICS 369-417 and M4.60's H4-H10/Student-t sections at 543-578.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | clean `'*ReadinessThrottleTests'` run at a00624df in the falsify worktree | gate: Done-when 1 | caught: 56/0 |
| E2 | flip drop `>` to `>=` (`fix: ReadinessThrottle.cs:185`), same suite | fix: ReadinessThrottle.cs:185, Done-when 1 (b), Done-when 8 | caught: 55/1, only HrvFallingShouldNotFireWhenTheDropIsExactlyTheThresholdAndLastNightIsUnderTheFloor red — round 1-2 pin holds at the new HEAD |
| E3 | flip floor `<` to `<=` (brief-mandated), same suite | fix: ReadinessThrottle.cs:185, Done-when 8 | caught: 55/1, only ...LastNightSitsExactlyOnTheFloor(lastNight: 50) red |
| E4 | diff the `BaseWireType` chain label sequences, f78a4b4 vs HEAD (`grep -oE '\? "[A-Za-z]+"'`) | fix: wireContract.test.ts:265-279 (the conflicted resolution) | caught: exactly one added label `? "ThrottleHrvFallingDto"` between ThrottleDayDto and SyncFailedEndpointDto; no branch dropped or duplicated |
| E5 | grep `HypothesisLag` in wireContract.json/types.ts/wireContract.test.ts at HEAD; mirror keys against the C# DTOs | fix: wireContract.json:542-569, types.ts:168-204 | caught: zero residue; `hrvFalling` on the day DTO after `shortSleep`, three settings keys incl. nullable `hrvIntervalsFloorMs` on both TS and JSON sides, matching ThrottleDayDto.cs/ThrottleSettings.cs/ThrottleHrvFallingDto.cs |
| E6 | `'*WireContractTests'` at HEAD (the JSON↔C# reflection gate) | gate: Done-when 3 | caught: 3/0 |
| E7 | `'*ThrottleComponentTests'` at HEAD | gate: Done-when 2 | caught: 22/0 |
| E8 | `git diff -w e21c30b..a00624d -- wireContract.test.ts` (the reformat commit) | fix: wireContract.test.ts tail | equivalent: 0 lines — whitespace-only re-indent one nesting level deeper, no order or content change |
| E9 | `diff <(git diff --stat f78a4b4..HEAD) <(git diff --stat 1ef13db..7bd1c83)`; rebase-delta file list | gate: rebase fidelity of the reviewed code | caught: stats identical (62 files, +829/−101); 7bd1c83..HEAD touches no lane production/test file, so rounds 1-3's green runs stand on byte-identical code |
| E10 | grep ANALYTICS.md §8 + M4.60 markers, API.md, PROJECT.md F-109 | gate: Done-when 6 | caught: both merged sides present (ANALYTICS 369-417 and 543-578; API 155/200-201; F-109 at PROJECT 74) |
### Findings
none
### Baselines
The 30 lane shots changed since f78a4b4 are byte-identical to the old lane's (the rebase delta changes only main's four
M4.60 `hypotheses-*.png`); round 1's 30-row table judges them and stands. No new lane shot.
### Outside the change
none
### Done-when
- 1 ReadinessThrottleTests green with (a)-(g) — met: E1 56/0 at a00624df; E2/E3 re-pin the drop and floor boundaries
- 2 ThrottleComponentTests + SettingsComponentTests — met: E7 22/0 re-run at HEAD; SettingsComponentTests 129/0 per the
  HEAD claim, file byte-identical to round 1's re-run (E9)
- 3 WireContract/ApiGolden/Export + wireContract.test.ts — met: E6 3/0 re-run at HEAD plus E4/E5 proving the merged
  chain mirrors main's post-M4.60 DTOs and the lane's addition; ApiGoldenSnapshotTests 20/0 and ExportComponentTests
  14/0 per the HEAD claim on byte-identical baselines (E9)
- 4 Vitest card/strip/settings — met: 1292 passed over 89 files at HEAD per the claim (old lane's 1296 minus M4.60's
  hypothesis-lag tests); SPA source byte-identical (E9), round 3 E4-E7 pins stand; own vitest re-run blocked, see Not
  reviewed
- 5 make visual + baselines listed — met: report's `## Visual baselines` lists all 30 changed shots; shots
  byte-identical to round 1's judged set (E9); `make visual` 86 passed / 26 skipped / exit 0 at HEAD per the claim,
  not re-run here (Not reviewed)
- 6 ANALYTICS.md §8, API.md, PROJECT.md F-109 — met: E10 greps at HEAD, both merged doc sides intact
- 7 report backtest with disclosure — met: docs/features/reports/M4.58.md (untracked draft in the main tree) has the
  Backtest section, discloses the post-change counts as the brief's pre-count "because the lane cannot deploy", and
  explains the 66 vs 67 short-sleep gap; stale shas noted under Observations
- 8 falsifier experiment (flip or drop `lastNightMs < hrv.Threshold`) — met: E2 (drop flip) and E3 (floor flip) both
  red on the boundary tests at a00624df in the falsify worktree
- 9 make check + check-task — pending: `make check` GREEN at HEAD per the claim; check-task runs after this GO
### Observations
- The report draft still cites the old lane's commits (0fc1e4c…7bd1c83, "HEAD 7bd1c83") and the old-lane vitest count
  1296; at the new HEAD the commits are f2b23f3…a00624d and the count 1292. Update before `make end-task`.
### Not reviewed
- Own vitest re-run at HEAD: falsifier-guard denied both `ln -s <repo>/…/node_modules …` and `cp -Rc` into the falsify
  worktree; relied on E4/E5 structural diffs, E6, and the implementer's 1292-green run instead.
- `make visual` not re-run (same node_modules constraint); the claim's 86/26/exit 0 stands, shots byte-identical (E9).
- SettingsComponentTests, ApiGoldenSnapshotTests, ExportComponentTests, MarkdownReportTests not re-run at HEAD:
  byte-identical inputs (E9) and the implementer's HEAD numbers stand.
- The M4.60/M5.30/M4.59 carry-ins themselves: main's landed work, outside this task's scope.
