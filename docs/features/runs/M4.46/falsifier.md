# M4.46 — falsifier

## Round 1 — e6e0cc68 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated the projector's override gate, the reprocess, the `required` binding and four controller
branches and ran the suites; I expected the override, survival, binding and branch tests to go red; the projector gate,
the planted reprocess delete, the `{}` binding and the 503/404/non-run branches all went red, while the set-vs-delete
branch survived a tautology mutation that could not change behaviour.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `ActivityProjector.cs:62` gate `isRun && input.WorkoutTypeOverride is { } overrideType` + `&& input.ActivityId < 0` (brief experiment 1: ignore the override) | fix: ActivityProjector.cs:62 | caught: ActivityProjectorTests 3 of 49 red (win-over-rules, pull-meta-treadmill-restore, keep-hiding-treadmill); `ProjectShouldIgnoreAManualOverrideOnANonRun` stayed green, so the gate's `isRun` half is separately guarded |
| E2 | plant `context.ActivityWorkoutOverrides.ExecuteDeleteAsync` in `ActivityProjection.ReprocessAsync` after the activities delete (brief experiment 2) | fix: ActivityProjection.cs:54 | caught: ActivitiesComponentTests 4 of 29 red incl. `…SurviveReprocessAndRuleEditsAsync` on `afterReprocess.WorkoutType`; caveat: E1 was co-applied in the same run, so E2's unique count-0 signature was not observed alone |
| E3 | drop `required` from `WorkoutTypeOverrideRequest.WorkoutType` (Amendment 2) | fix: WorkoutTypeOverrideRequest.cs:7 | caught: `WorkoutTypeOverrideShouldAnswerBadRequestForAMissingOrUnknownTypeAsync` `{}` theory red on `response.StatusCode` (200 + cleared instead of 400) |
| E4 | controller PUT: 503 -> 500 in the no-database branch (`ActivitiesController.cs:128`) | fix: ActivitiesController.cs:126 | caught: EndpointInventoryComponentTests 3 of 111 red (the no-database theories answer 500 instead of 503) |
| E5 | controller PUT: 404 -> 400 in the unknown-activity branch (`ActivitiesController.cs:134`) | fix: ActivitiesController.cs:132 | caught: ActivitiesComponentTests red (2 of 29 with E6; `…AnswerNotFoundForAnUnknownIdAsync` is the 404 witness) |
| E6 | controller PUT: non-run gate `!= ActivityKind.Run && stored.Facts.DistanceM < 0` (never fires, `ActivitiesController.cs:137`) | fix: ActivitiesController.cs:137 | caught: ActivitiesComponentTests red (`…AnswerBadRequestForANonRunAsync`; the second of the 2 reds) |
| E7 | controller PUT: set-vs-delete gate made a tautology in the wrong direction (`is { } workoutType && activityId > 0`) | fix: ActivitiesController.cs:143 | equivalent: for a null body the first conjunct is false so Delete runs, for a value it is true so Set runs — identical to the original; the branch's else path stays unproven (see Not reviewed) |
### Findings
1. The change's proof is incomplete at the round cap: `tools/check.py verdict --task M4.46 --base 041341a6` reports 25
   unnamed added branches (`-v` for the list; highlights `ActivityProjector.cs:61,64,101`, `ActivityProjection.cs:207`,
   `ActivitiesController.cs:143-153`, `ActivityWorkoutOverrideStore.cs:32,36`, `ActivityDrawerView.tsx:36,38,44`,
   `ActivityDrawer.tsx:74`), so the stamp is refused; nothing is known-wrong. Smallest fix: a re-check round running the
   mutations listed in Not reviewed; the `catch` at `ActivitiesController.cs:149-153` may also need a new component test
   that corrupts a stored run blob, since no shipped test can trigger it.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | run drawer "Workout type" row: old shot plain text "Long run Z2", new shot a bordered right-aligned select reading "Long run Z2" with chevron, label level with the field, no fill | right: control replaces the text in place, label and value aligned, nothing hover-only |
| interactions.spec.ts/activity-run-mobile-light.png | same row at 375 px: select box ~44 px tall (h-11), right-aligned, label left | right: touch target met by the rendered control, no brand fill |
### Outside the change
none
### Done-when
- Migration — met: file read at diff; SchemaMappingTests green at HEAD (claim: 330 passed; my clean-HEAD Analytics run
  49/49 green)
- Models & wire contract — met: diff read; wireContract.test.ts descriptor + json updated; golden baselines carry
  `workoutTypeOverridden: false`
- Analytics — pending: projector gate, treadmill decoupling ternary and non-run guard rows unfinished at the cap (E1
  covers the gate)
- Storage — pending: `ActivityStore` flag and store upsert branch rows unfinished at the cap
- Projection & API — pending: `TryGetValue` ternary and the `catch (ProjectionIntegrityException)` rows unfinished at
  the cap; E2-E6 cover projection wiring and the controller branches
- SPA — pending: view select / reset-button / drawer-alert branch rows unfinished at the cap (no SPA mutation was run
  this round)
- Docs & goldens — met: diff stat shows DATA-MODEL/API/ANALYTICS and both API goldens
- Red-first tests — met: claim lists CS0117/CS1729/CS0117 at BASE and 7 failing SPA tests; my E1-E6 show the shipped
  tests do go red on mutations
- Falsifier experiment — pending: E1 and E2 run (both red as the brief requires); E2's clean single-mutation run left to
  a re-check round
- Visual — met: both changed shots judged right above; claim 86 passed
- make check / check-task — pending: check-task and the report
### Observations
none
### Not reviewed
Round stopped at the 40-call cap with these added branches unmutated, each needing a row next round:
`ActivityProjector.cs:61` (`isTreadmill ? null : …`), `ActivityProjector.cs:64` (treadmill decoupling ternary),
`ActivityProjection.cs:207` (`TryGetValue ? … : null`), `ActivitiesController.cs:149-153`
(`catch (ProjectionIntegrityException)` — no shipped test can trigger it: no PUT test corrupts a stored blob,
`grep -rn "workout-type" src/Autonomics.ComponentTests` shows no 500/integrity case), `ActivitiesController.cs:147-150`
(else/Delete path), `ActivityWorkoutOverrideStore.cs:33` (`if (entity is null)` update path — no test saves twice), and
the SPA gates `ActivityDrawerView.tsx:37` (kind/known if), `ActivityDrawerView.tsx:47` (reset `&&`),
`ActivityDrawer.tsx:73` (alert `&&`). Also unrun: the one-day-reprocess date mutation (`From/To` ±1 day) and the
full-suite re-runs (ComponentTests 713, vitest 1263, make check, make visual) — the claim's outputs are unverified
beyond my filtered runs. `tools/check.py verdict` will refuse the stamp until those rows exist.

## Round 2 — 7c36c4e1 (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I mutated the projector's decoupling gate, override gate, override treadmill ternary and non-run type
side, the projection's override lookup, the store's update path, the controller's delete path, the one-day range and
the integrity catch, the five SPA gates, and re-ran the brief's two experiments clean; I expected every mutation's
witness to go red; all of them did on exactly their witnesses (E1-E14, E16), the `?? ""` probe stayed green because
its only call site guards non-null (E15), and the clean re-runs gave the gate 463/477 red without the component suite
(E4) and the planted reprocess delete 607 red with only the delete able to redden it (E16). Full re-runs in the
falsifier worktree afterwards: ComponentTests 715/715, vitest 1264/1264, make visual 86 passed, make check green on
every lane-relevant check (its two FAILs are the detached worktree's root-commit BASE artifacts, see Not reviewed).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | keep the fit decoupling on treadmills (drop the `isTreadmill ? null` side at :61) | fix: ActivityProjector.cs:61 | caught: HideDecouplingAndTreadmillType…SubSport + HideTheFitDecoupling…MetaOnlyTreadmill red, 39/49 |
| E2 | override no longer nulls the decoupling when it is the treadmill (:66 ternary) | fix: ActivityProjector.cs:66 | caught: KeepHidingTheDecouplingWhenTheOverrideIsTheTreadmill red |
| E3 | the non-run side of the type ternary answers "other" instead of null (:101) | fix: ActivityProjector.cs:101 | caught: GiveNoWorkoutTypeToAnythingButARun (4 theory rows) + IgnoreAManualOverrideOnANonRun red |
| E4 | clean re-run of round 1 E1: gate `isRun && override` never fires, projector suite only | fix: ActivityProjector.cs:62 | caught: WinOverTheRules + PullAMetaTreadmillRunOutdoor red, 46/49, no component suite co-applied |
| E5 | projection passes null instead of the stored override (:207 `TryGetValue` ternary) | fix: ActivityProjection.cs:207 | caught: 4/31 red — saved, survive, localday, replace; clean single mutation |
| E6 | store update path no longer writes the type (else body drops the assignment) | fix: ActivityWorkoutOverrideStore.cs:32-37 | caught: ReplaceAnEarlierOverride red — detail still "threshold" after the second PUT |
| E7 | controller else path no longer deletes the override | fix: ActivitiesController.cs:147-150 | caught: ResetShouldClearTheOverride red (override survives a null PUT) |
| E8 | integrity catch answers 400 instead of 500 | fix: ActivitiesController.cs:156-159 | caught: KeepTheStoredWriteWhenTheReprocessAfterItFails red on the status |
| E9 | one-day reprocess range shifted one day back (`From/To` -1) | fix: ActivitiesController.cs:154 | caught: saved + localday red on the stale row; unique once E6-E8 are shown green on them |
| E10 | drawer alert renders when the save is not errored (inverted `&&`) | fix: ActivityDrawer.tsx:74 | caught: success test's no-alert assertion and the inline-error test both red |
| E11 | view cell guard never fires (`if (false)`) | fix: ActivityDrawerView.tsx:38 | caught: keeps-a-non-runs-read-only + shows-an-unknown-workout-type red |
| E12 | select never disabled (`disabled={false}`) | fix: ActivityDrawerView.tsx:44 | caught: disables-the-runs-workout-type-control-while-saving red |
| E13 | reset button drops the "drawer can reset" conjunct | fix: ActivityDrawerView.tsx:51 | caught: shows-the-reset-button-only… case 3 (no handler) red |
| E14 | workout-type row guard `!== null` → `!== undefined` (null passes) | fix: ActivityDrawerView.tsx:88 | caught: strength-stats + read-only tests red (empty row on a null type) |
| E15 | probe `?? ""` → `?? "unknown"` in the cell | fix: ActivityDrawerView.tsx:36 | equivalent: the only call site (:88) renders the cell only when workoutType is non-null, so the fallback cannot fire; probe green |
| E16 | clean re-run of round 1 E2: plant the overrides delete in ReprocessAsync, batch of four | fix: ActivityProjection.cs:54 | caught: SurviveReprocessAndRuleEdits red; store/delete/catch/date provably stay green on 607 |
### Findings
none
### Outside the change
none
### Done-when
- Migration — met: round 1 diff read, SchemaMappingTests green; the fix commit changes no migration
- Models & wire contract — met: round 1 diff + wireContract tests; the fix commit changes no contract
- Analytics — met: E1-E4 red the override win, both decoupling ternaries and the non-run side
- Storage — met: E6 reds the replace test on the stale update; round 1 schema/wire tests green
- Projection & API — met: E5 4/31 clean, E8 status red, E9 stale-day red, E16 survival red
- SPA — met: E10-E14 red the alert, kind/known, disabled, reset-visibility and row gates; E15 equivalent
- Docs & goldens — met: round 1 diff stat; the fix commit changes no doc or golden
- Red-first tests — met: E1-E16 show every new witness (7c36c4e's four tests) goes red on its mutation
- Falsifier experiment — met: both brief experiments clean — E4 gate alone, E16 delete alone
- Visual — met: round 1 judged both changed shots right; the fix commit touches no visual
- make check / check-task — pending: check-task after the GO; my re-runs: check green on the lane's checks, 715/715,
  1264/1264, make visual 86 passed
### Observations
none
### Not reviewed
The reset gate's other conjunct (`detail.workoutTypeOverridden &&` at ActivityDrawerView.tsx:51): E13 drops the
handler conjunct only; dropping the overridden conjunct (case 2's witness) was not run, so that half rests on the
new test's structure. `make check` in the detached falsifier worktree resolves BASE to the root commit, so its
ruff-strict (main's own tools/check.py:2603, the lane's diff touches no tools) and tests-fail-at-base rows are
artifacts of that fallback, not of the lane; the claim's suite counts re-derived instead: 715 (713 + 2 new tests)
and 1264 (1263 + the new view test).

## Round 3 — be2b2f21 (re-check of round 2)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I reverted the fix to the exact defect state the user reported (the source-keyed hide back before the
override block, the override no longer touching decoupling) and to the exact 7c36c4e1 state (the same plus the
in-block reassignment), mutated the new single decision line to never-hide and to always-hide, re-ran the two branch
lines this commit shifted — the override gate at `ActivityProjector.cs:59` and the type ternary at `:100` — at their
new lines, and dropped the round-2 reset-gate conjunct in the untouched SPA. I expected the user's three witnesses to
fire on the defect state; only the new rule-treadmill test at 7c36c4e1 (the literal defect absent there, and the
red-first claim); every hide test and every keep test on the two poles; the four override witnesses on the gate line
and the non-run witnesses on the ternary line; and the not-overridden SPA case. Everything fired on exactly those
witnesses. The revert runs each needed the unused `using Autonomics.Models;` dropped mechanically (IDE0005 fails the
build otherwise): the removed line is the file's only named `WorkoutType` reference, which confirms the
single-decision-point claim structurally.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | probe 1, defect state: `var decoupling = isTreadmill ? null : fit?.DecouplingPercent;` before the override block, final-type line deleted, the override block no longer touches decoupling | fix: ActivityProjector.cs:66 | caught: 4 of 51 red — `…PullAFitTreadmillRunOutdoorAndRestoreItsDecoupling`, `…PullAMetaTreadmillRunOutdoorAndRestoreItsDecoupling`, `…HideTheDecouplingWhenARuleClassifiesARunAsATreadmill`, `…KeepHidingTheDecouplingWhenTheOverrideIsTheTreadmill`: all three witnesses the user named fire, plus the pre-existing override-treadmill hide |
| E2 | probe 1, exact 7c36c4e1 state: the same source-keyed line plus the in-block `decoupling = overrideType == WorkoutType.Treadmill ? null : …` reassignment, no final-type line | fix: ActivityProjector.cs:66 | caught: 1 of 51 red — `…HideTheDecouplingWhenARuleClassifiesARunAsATreadmill` only, `should be null but was 4.5m` at ActivityProjectorTests.cs:399: the literal defect was absent at 7c36c4e1 (both restore pins green) and the red-first claim reproduces exactly (total 51, failed 1) |
| E3 | the new ternary never hides (`var decoupling = fit?.DecouplingPercent;`) | fix: ActivityProjector.cs:66 (true side) | caught: 4 of 51 red — `…KeepHidingTheDecouplingWhenTheOverrideIsTheTreadmill`, `…HideDecouplingAndTreadmillTypeForAFitTreadmillSubSport`, `…HideTheDecouplingWhenARuleClassifiesARunAsATreadmill`, `…HideTheFitDecouplingOfAMetaOnlyTreadmillRun`: M4.63's hide is witnessed on all four paths (FIT, meta, rule, override) |
| E4 | the new ternary always hides (`var decoupling = (decimal?)null;`) | fix: ActivityProjector.cs:66 (false side) | caught: 4 of 51 red — both restore pins plus `…CarryTheFitCadenceLockSecondsOnAnOutdoorRun` and `…TakeRecordDerivedValuesFromTheFitAndSessionValuesFromTheMeta`: the keep side has witnesses predating this commit |
| E5 | round-2 E4 re-run at the shifted line: the override gate never fires (`… is { } overrideType && input.ActivityId < 0`) | fix: ActivityProjector.cs:59 | caught: 4 of 51 red — `…LetAManualOverrideWinOverTheRules`, `…PullAMetaTreadmillRunOutdoor…`, `…PullAFitTreadmillRunOutdoor…`, `…KeepHidingTheDecouplingWhenTheOverrideIsTheTreadmill` |
| E6 | round-2 E3 re-run at the shifted line: the type ternary's else side answers "other" instead of null | fix: ActivityProjector.cs:100 | caught: 5 of 51 red — `…GiveNoWorkoutTypeToAnythingButARun` (4 theory rows) and `…IgnoreAManualOverrideOnANonRun` |
| E7 | round-2 owe, SPA untouched by this commit: the reset gate drops `detail.workoutTypeOverridden &&` | fix: ActivityDrawerView.tsx:51 | caught: `shows the reset button only for an overridden run the drawer can reset` red (1 of 15) on case 2 (not overridden → no button); with round 2 E13 (handler conjunct, case 3) both conjuncts now have a witness, so the owe is closed |
### Findings
none
### Outside the change
none
### Done-when
- Amendment: an M4.46 override of a mislabelled treadmill run restores its decoupling — met: clean run
`dotnet test --project src/Autonomics.Analytics.Tests --filter-class Autonomics.Analytics.Tests.ActivityProjectorTests`
  51/51 at be2b2f21; E1 reddens the restore path (4 red)
- Amendment: M4.63 keeps the decoupling computed — met: `--filter-method "*Treadmill*"` 8/8 green; no-override
  treadmills stay hidden (`…HideDecouplingAndTreadmillTypeForAFitTreadmillSubSport`,
  `…HideTheFitDecouplingOfAMetaOnlyTreadmillRun`); E3 proves those hides are real (4 red on never-hide);
  RunClassifier.cs:39 still returns Treadmill for treadmill sources
- The user's literal scenario (probe 2) both ways — met: FIT-derived treadmill + LongZ2 override → 4.5m
  (`…PullAFitTreadmillRunOutdoor…` green at HEAD, red under E1); FIT-derived treadmill, no override → hidden (green at
  HEAD, red under E3); the PUT-to-projector wiring is round 2 E5's proof and this commit does not touch it
- Red-first of the new tests (claim) — met: E2 reproduces the claimed signature exactly at 7c36c4e1+tests (total 51,
  failed 1, `row.DecouplingPercent should be null but was 4.5m`)
- Gap (b) premise (claim: a rule can type an outdoor run as treadmill) — met: RunClassificationRule.cs:16 is a bare
  `required WorkoutType` with no validator, and the new test exercises exactly that rule
- Version window (claim "stays 4; main is 3") — met: lane HEAD ActivityProjector.cs:19 `public const int Version = 4;`,
  main checkout ActivityProjector.cs:16 `= 3`; the fix commit does not touch it
- Scope of the fix commit — met: `git diff --stat 7c36c4e1..be2b2f21` is ActivityProjector.cs +
  ActivityProjectorTests.cs, both in the brief's Touch list; no suppression, no tools edit, no DTO/route/schema
  change, no PNG changed
- make check / check-task / report — pending: the implementer's gates after this GO; my re-runs are the affected
  surface only (51/51, 8/8, and E7's 14 of 15 green with the gate dropped)
### Observations
- The claim's behaviour change (2) is real and disclosed: RunClassifier.cs:31-33 gives non-runs Type=null, so a non-run
  with `fit.IsTreadmill=true` now keeps decoupling where the source-keyed hide nulled it. A non-run's FIT is not a
  treadmill session, so no shipped input reaches it; informational.
- Every removal of line 66 fails the build with IDE0005 unless `using Autonomics.Models;` goes with it (the three
  revert runs each needed it): the line is the file's only named `WorkoutType` reference, so the single-decision-point
  claim holds structurally — no second place can key the hide.
### Not reviewed
- No full-suite re-runs this round: round 2 ran 715/715 ComponentTests, 1264/1264 vitest and make visual 86 at
  7c36c4e1; this commit moves one projector line and adds two projector tests, and `grep -rn treadmill` over
  src/Autonomics.ComponentTests sources is empty, so no component fixture, golden or seeded run has a treadmill final
  type and those suites cannot move. Round 1's `ActivityProjector.cs:61`/`:64` rows are superseded: those lines no
  longer exist and the behaviour they named is re-mutated at the shifted lines by E5 and E6.
- Round 2's SPA reset-gate owe is closed by E7. Its detached-worktree `make check` artifact note (BASE resolves to the
  root commit there) stands; the claim's `make check` GREEN at be2b2f21 is the implementer's, not re-derived.
