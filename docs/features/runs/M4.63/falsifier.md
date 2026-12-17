# M4.63 — falsifier

## Round 1 — 4a6dd921 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated every branch line the diff adds to production code in my scratch worktree — the cadence-lock
predicate and its three arms, the hold accounting, the treadmill guards, the RunComparisons basis/flag/minute lines,
the Markdown column and flag cells, the validator bounds, the SettingsController reprocess conditions, the projector
treadmill check and the SPA warning/note/pace-hiding/validation branches — and ran the named test classes; I expected
every mutation to go red. Thirty mutations went red; five did not: the two cadence-lock thresholds in the
SettingsController reprocess condition (the new component test also empties the rules, so `RulesDiffer` fires
regardless), the `typeKey == "treadmill_running"` arm of the projector's treadmill check (no test gives a meta-only
treadmill run a FIT decoupling), the client `rulesChanged` flag on a threshold-only change, and the cadence inputs'
Required and whole-number arms. All five are proof gaps, not behaviour bugs: the shipped code is correct.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `heartRate > cadenceLockHrBpm` → `+ 100000` (predicate never locks) | fix: FitScalarExtractor.cs:37 | caught: 4 red (60 s hold, timer stop, thresholds, decoupling); actual zones `[0, 60, 0, 0, 60]` show the lock record's HR inheriting Z5 |
| E2 | deleted the pre-rule treadmill block in `RunClassifier.cs` | fix: RunClassifier.cs:34-38 | caught: RunClassifierTests 2 red, ActivityProjectorTests 3 red |
| E3 | `excluded += (int)held` → `excluded += 1` | fix: HrZoneSeconds.cs:55 | caught: 60 s hold (1≠60), timer stop (1≠40), thresholds (2≠120) red; the decoupling test stays green only because its holds are 1 s |
| E4 | `MinMovingSpeedMps` 1.0 → 0.0 | fix: FitScalarExtractor.cs:38 | caught: stopped-runner and below-1 m/s tests red (GPS drift at the light counted as lock) |
| E5 | ternary branches swapped so treadmill runs get the predicate | fix: FitScalarExtractor.cs:35-37 | caught: `CadenceLockShouldNotFilterATreadmillRun` red (excluded 60≠null, Z5 seconds lost) |
| E6 | `exact.Round(..., basis == HeartRate)` → `exact.Round(..., false)` at the call site | fix: RunComparisons.cs:81 and RunComparisons.cs:207-209 | caught: isolate test red on the `(null, null, null)` pace-delta assertion |
| E7 | removed the `HeartRate ? InsufficientData` arm of `Judge` | fix: RunComparisons.cs:50 | caught: isolate test red on the verdict assertion |
| E8 | `IsHardWorkout(...) && HrSource != "strap"` → `||` | fix: RunComparisons.cs:58 and RunComparisons.cs:94 | caught: flag theory 3 cases red (strap longZ2, optical sprint, optical intervals with strap) |
| E9 | deleted both `CadenceLock*` conditions of the reprocess `if` | Done-when 2, fix: SettingsController.cs:77-79 | escaped: SettingsComponentTests 111/111 green — the new test PUTs `rules: []`, which differs from the 8 stored defaults, so `RulesDiffer` alone triggers the reprocess |
| E10 | `lockColumn` gate `is > 0` → `is > 100` | fix: MarkdownReport.cs:304 | caught: `RenderShouldShowAnExcludedCadenceLockColumn...` red (no `Cad lock min` header) |
| E11 | `MinCadenceLockHrBpm` 100 → 0 | fix: SettingsValidator.cs:48 | caught: 99-bpm theory case red |
| E12 | removed the `hrSourceFlagged` marker branch | fix: RunGroupView.tsx:153 and RunGroupView.tsx:166-168 | caught: "warns prominently when a hard session has no strap heart rate" red |
| E13 | `toRequest` PUT body drops `runClassification` | fix: form.ts:94 | caught: "shows the cadence-lock thresholds and saves changed ones with the rules intact" red |
| E14 | `shownByBasis` → `paceOnly || basis !== "heartRate"` inverted | fix: RunGroupView.tsx:119 | caught: "hides the pace columns and the pace deltas of a heart-rate group" red |
| E15 | pace arm `OneKilometer / speed > cadenceLockPaceSPerKm` → `> 0` | fix: FitScalarExtractor.cs:39 | caught: thresholds test red on the relaxed-pace case (locks at 600 s/km) |
| E16 | `points` keeps original HR (no nulling before decoupling) | fix: FitScalarExtractor.cs:43 | caught: `CadenceLockShouldExcludeLockRecordsFromDecoupling` red |
| E17 | `CadenceLockExcludedS = isTreadmill ? 0 : ...` | fix: FitScalarExtractor.cs:62 | caught: treadmill test red (0≠null) |
| E18 | `floors is not null && anyHeartRate` → `anyHeartRate` | fix: HrZoneSeconds.cs:74 | caught: `ZonesShouldBeNullWithoutAProfile` red |
| E19 | treadmill group basis → `SteadyState` | fix: RunComparisons.cs:64 | caught: isolate and single-treadmill tests red on `Basis` |
| E20 | `CadenceLockExcludedMin` → `Rounded(null, 1)` | fix: RunComparisons.cs:95 | caught: minutes test red (1.6≠null) |
| E21 | `typeKey == "treadmill_running" ||` arm of the projector treadmill check removed | fix: ActivityProjector.cs:37 | escaped: ActivityProjectorTests 44/44 green; a meta-only treadmill run with FIT decoupling keeps its decoupling and nothing notices |
| E22 | validator bounds 250→251, 180→179, 900→901 | fix: SettingsValidator.cs:27-29 | caught: 4 red (251, 179, 901 cases) |
| E23 | `DecouplingPercent = isTreadmill ? null : ...` → plain `fit?.DecouplingPercent` | fix: ActivityProjector.cs:75 | caught: `ProjectShouldHideDecouplingAndTreadmillTypeForAFitTreadmillSubSport` red |
| E24 | read only: `floors` ternary | fix: HrZoneSeconds.cs:21 | equivalent: zones are still nulled at :74 when `floors` is null, so building them anyway changes nothing observable |
| E25 | read only: `floors is null` continue | fix: HrZoneSeconds.cs:59 | equivalent: with `floors` null `ZoneResult.Zones` is null at :74; the skip only avoids accumulating into a discarded array |
| E26 | `ZoneProfileId = zoneSeconds is null ? null : zoneProfile?.Id` → `zoneProfile?.Id` | fix: FitScalarExtractor.cs:63 | caught: `ZonesShouldBeNullWithoutHeartRate` red (profile present, no HR: the profile id leaked) |
| E27 | `isCadenceLock?.Invoke(points[i]) == true` → `== false` | fix: HrZoneSeconds.cs:53 | caught: 8 red — lock records take zone time and every exclusion count inverts |
| E28 | pace check `is < MinCadenceLockPaceSPerKm` → `MinCadenceLockPaceSPerKm - 1` | fix: SettingsValidator.cs:53 | caught: 179 s/km theory case red |
| E29 | both `if (lockColumn)` → `if (!lockColumn)` | fix: MarkdownReport.cs:324 and MarkdownReport.cs:350 | caught: column test red (minutes cell and delta dash land in the wrong tables) |
| E30 | `HrSourceFlagged ? ... (no strap) ...` → plain `Text(s.HrSource)` | fix: MarkdownReport.cs:329 | caught: `RenderShouldMarkAFlaggedHardRunInTheHrSourceColumn` red |
| E31 | header ternary → always the short header | fix: MarkdownReport.cs:359 | caught: column test red (`Cad lock min` gone) |
| E32 | `excluded !== null && excluded > 0 &&` → `true &&` on the lock note | fix: RunGroupView.tsx:172 | caught: cadence-minutes test red (a plain session shows "min cadence lock") |
| E33 | SessionRow's `columns.filter(shownByBasis...)` dropped | fix: RunGroupView.tsx:177 | caught: hides-pace test red (pace columnheaders present) |
| E34 | `noSummary`'s `group.basis === "heartRate"` → `=== "peak"` | fix: RunGroupView.tsx:220 | caught: single-session labels/summary tests red (peak groups get the treadmill line) |
| E35 | read only: `title`/`className` ternaries in the header map | fix: RunGroupView.tsx:201-202 | equivalent: re-indented copies of the BASE expressions, byte-identical on the minus side of the diff |
| E36 | `rulesChanged: thresholdsChanged || ...` → `!rulesPristine(...)` only | fix: SettingsPage.tsx:124 | escaped: 68/69 green; no test pins the client reprocess flag on a threshold-only change |
| E37 | `!Number.isInteger(number)` → `false` (whole-number arm dead) | fix: form.ts:87 | escaped: no test enters a fractional cadence threshold |
| E38 | `text === ""` → `text === "x"` (Required arm dead) | fix: form.ts:85 | escaped: no test clears a cadence input; the batch's one red, "sends nothing for an empty throttle field", is a throttle-path test |
| E39 | `else` arm dead so the edited threshold is never assigned | fix: form.ts:89 | caught: the save test red under `-t "cadence-lock thresholds"` (1 failed, 57 skipped) |

### Findings
1. The Done-when clause "saving changed thresholds triggers `ReprocessActivitiesAsync`" has no discriminating test:
   `PutSettingsShouldReprojectActivitiesWhenTheCadenceLockThresholdsChangeAsync` replaces the whole
   `runClassification` with `rules: []`, which differs from the 8 stored defaults, so `RulesDiffer` fires the
   reprocess even with both threshold conditions deleted (E9: 111/111 green) —
   `dotnet test src/Autonomics.ComponentTests --filter-class Autonomics.ComponentTests.SettingsComponentTests` in the
   worktree with `SettingsController.cs:77-79` reduced to the rules condition — smallest fix: in that test mutate only
   the threshold keys of the fetched settings (`settings["runClassification"]!["cadenceLockHrBpm"] = 150;`) and keep
   the fetched rules, so the red/green hinges on the thresholds.
2. `ActivityProjector.cs:37`'s `typeKey == "treadmill_running"` arm is unproven: deleting it leaves all 44
   ActivityProjectorTests green (E21), because no test gives a meta-only treadmill run a FIT decoupling; the arm's
   only unique effect is nulling `DecouplingPercent` there (classification is also guarded by `RunClassifier`) —
   `dotnet test src/Autonomics.Analytics.Tests --filter-class Autonomics.Analytics.Tests.ActivityProjectorTests` with
   the arm removed — smallest fix: give `ProjectShouldGiveATreadmillRunningRunItsOwnTypeWithoutARule` (or a new case)
   a `Fit() with { DecouplingPercent = 4.5m }` and assert `row.DecouplingPercent.ShouldBeNull()`.
3. The client-side cadence-lock form validation and the `rulesChanged` flag on a threshold-only change are untested:
   E36-E38 (dead Required arm, dead whole-number arm, flag dropped) leave 68/69 green —
   `npx vitest run src/settings/SettingsPage.test.tsx src/settings/SettingsFormView.test.tsx` in the worktree with
   those three mutations — smallest fix: three cases in `SettingsPage.test.tsx`: clear a cadence input and expect the
   "Required" description with no PUT; type `1.5` and expect "Enter a whole number"; change only a threshold and
   expect `rulesChanged` true (the save call's flag).

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/settings-desktop-light.png | new "Cadence lock" card between Personal targets and Run classification: two labelled int inputs (162, 390), each help line under its field naming the range and 6:30/km; labels sit directly above their fields | right: card reads at a glance, no hover-only text, no brand fill, section order otherwise as BASE |
| pages.spec.ts/settings-desktop-dark.png | same card in dark theme; hairline borders and muted help text legible against the dark surface | right: labels aligned with their inputs, contrast adequate, nothing else moved |
| pages.spec.ts/settings-mobile-light.png | card stacks to one column; each input full width like every other numeric field on the page, help under the input | right: touch targets are the same full-width fields as the throttle card, visible in the shot, not read off a class name |
| pages.spec.ts/settings-mobile-dark.png | same stacked card in dark; label above each input, help below | right: readable, aligned, no solid fill |

### Outside the change
none

### Done-when
- M4.63 (hard-run HR flag) — met: RunComparisonsTests 101/0 (flag theory incl. strap and sprint negatives),
  MarkdownReportTests 21/0 ("optical (no strap)"), RunGroupView warn test red under E12.
- M4.63 (cadence-lock settings & exclusion) — NOT met: validator 26/0, settings card and save-preserve proven (E13,
  E39 red), but the server reprocess-on-threshold clause is proven only by the blind test of finding 1 (E9 escaped).
- M4.63 (FIT filter & storage) — met: FitScalarExtractorTests 56/0, FitSampleGoldenTests 4/0, migration column mapped
  (`AutonomicsDbContext`, `ActivityEntity`), 95 s → 1.6 min (RunComparisonsTests), display proven by E10/E12 reds.
- M4.55 (treadmill category & HR-only comparison) — met: E2/E5/E19 reds, isolate/single/total-runs tests green,
  `ActivityKinds.cs` untouched per scope.
- Wire contract & goldens — met: vitest 1248/1248 (wireContract.test), `api-runs-comparisons.json`, `api-settings.json`,
  `ExportMarkdown.md` in the diff.
- Red-first tests — met: every new test went red under its own mutation this round (E1-E39).
- Falsifier experiment (1)(2) — met: E1 and E2 above, both red as the brief predicts.
- Visual — met: 4 baselines changed and judged above; `make visual` green claimed, not re-run here.
- `make check` then `make check-task` green — pending: check-task runs after the GO; make check not re-run (every
  affected class green in this round's clean pass: 56/4/44/73/101/21/26/111/20/8/25 and vitest 1248/1248).

### Observations
- The `/runs` visual fixture only gains the two new DTO fields as inert values (`hrSourceFlagged: false`,
  `cadenceLockExcludedMin: null`), so the runs shots are unchanged; the badge, the lock note and the treadmill group
  are proven by unit tests only, which the brief's "may change" allows.
- `db/migrations/20261217000000_activity_cadence_lock.sql` ends without a newline.

### Not reviewed
`make check`, `make check-task` and `make visual` not re-run (implementer runs them after the GO); the BASE PNGs were
extracted with `git show` but judged against the new shots and the known BASE page structure rather than opened
side-by-side at the tool-call cap.

## Round 2 — fdc4c6e0 (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-ran the five escaped round-1 mutations (E9, E21, E36-E38) against the three new tests in my
worktree at fdc4c6e0; I expected each to go red now that the tests discriminate; all five did, each failing exactly
its own new test, and the clean runs are green (SettingsComponentTests 111/0, ActivityProjectorTests 45/0, 59/59).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | deleted both `CadenceLock*` conditions of the reprocess `if` (round-1 E9) | Done-when 2, fix: SettingsController.cs:77-79 | caught: SettingsComponentTests 110/1 — only `PutSettingsShouldReprojectActivitiesWhenTheCadenceLockThresholdsChangeAsync` red; the test now mutates only `cadenceLockHrBpm` on the stored node, rules kept, so `RulesDiffer` cannot fire |
| E2 | removed the `typeKey == "treadmill_running" \|\|` arm (round-1 E21) | fix: ActivityProjector.cs:37 | caught: ActivityProjectorTests 44/1 — only `ProjectShouldHideTheFitDecouplingOfAMetaOnlyTreadmillRun` red (`DecouplingPercent.ShouldBeNull()`); the new case gives a meta-only treadmill run `Fit()` with decoupling 4.5 |
| E3 | `rulesChanged: thresholdsChanged \|\| …` → `!rulesPristine(…)` only (round-1 E36) | fix: SettingsPage.tsx:124 | caught: vitest 58/1 — only "shows the cadence-lock thresholds and saves changed ones with the rules intact" red; it now also asserts the "Activities reprocessed with the new rules" line |
| E4 | `!Number.isInteger(number)` → `false` (round-1 E37) | fix: form.ts:87 | caught: vitest 58/1 — only "refuses an empty or fractional cadence-lock threshold and sends nothing" red (no "Enter a whole number", PUT sent for 162.5) |
| E5 | `text === ""` → `text === "x"` (round-1 E38) | fix: form.ts:85 | caught: vitest 58/1 — same test red on the cleared input (no "Required", PUT sent) |
| E6 | read-only BASE probe of the new projector test's target | fix: ActivityProjector.cs:37 | caught: at 40c67669 `ActivityProjector.cs` has no `isTreadmill`/typeKey arm (decoupling passes through at :70) — the new test fails on BASE |
| E7 | read-only BASE probe of the new component test's target | fix: SettingsController.cs:77 | caught: at 40c67669 the reprocess `if` is `RulesDiffer`-only — a threshold-only PUT never reprojects, the new test fails on BASE |
| E8 | read-only BASE probe of the new validation test's target | fix: form.ts:85 | caught: at 40c67669 `form.ts` has no cadence-lock loop (the arms at :85-88 post-date BASE) — the cadence inputs and the new test fail on BASE |

### Findings
none

### Outside the change
none

### Done-when
- M4.63 (hard-run HR flag) — met: RunComparisonsTests 101/0, MarkdownReportTests 21/0, E12/E30 reds (round 1).
- M4.63 (cadence-lock settings & exclusion) — met: round-1 gap closed — E1 above: with both threshold conditions
  deleted the component test goes red (110/1); clean 111/0. Validator 26/0, save-preserve E13/E39 reds stand.
- M4.63 (FIT filter & storage) — met: FitScalarExtractorTests 56/0, E10/E16/E17/E26/E27 reds, migration (round 1).
- M4.55 (treadmill category & HR-only comparison) — met: round-1 E2/E5/E19 reds stand; E2 above closes the projector
  arm gap (44/1 clean 45/0).
- Wire contract & goldens — met: vitest 1248/1248, `api-runs-comparisons.json`, `api-settings.json`,
  `ExportMarkdown.md` in the diff (round 1); the diff since 4a6dd92 is test-only, contracts untouched.
- Red-first tests — met: the three new tests were added after round 1's escapes and each is red under its own
  mutation (E1-E5) and absent-or-failing at BASE (E6-E8).
- Falsifier experiment (1)(2) — met: E1/E2 of round 1, both red.
- Visual — met: 4 baselines changed and judged right (round 1); no PNG changed since 4a6dd92 (diff is test-only).
- `make check` then `make check-task` green — pending: check-task runs after this GO; this round re-ran the three
  named classes clean (111/0, 45/0, 59/59) at fdc4c6e0.

### Observations
none

### Not reviewed
none — the diff since 4a6dd92 is three test files inside Scope (`src/Autonomics.ComponentTests/`,
`src/Autonomics.Analytics.Tests/`, `ClientApp/src/settings/`); no production line changed, so round 1's CODE
coverage of the production diff still holds, and every new test's target was mutated once this round.
