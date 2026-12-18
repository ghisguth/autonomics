# M4.59 — falsifier

## Round 1 — a27052f1 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I mutated each branch the diff adds plus the brief's two falsifier experiments in my scratch worktree; I
expected every key line to go red. The brief's (1) and (2) went red, as did the clip guard, the validator range check,
the Markdown Template column, both controller wirings and both SPA cells — but three mutations survived: the controller
never passes the stored RunClassification to WeeklyRollups (Done-when 4, Amendment 1), and two Amendment 2 rules (0-min
strength slot off; a week scored only when it ends strictly before today) have no test that can fail.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | StrengthProgression.cs:69 → `plannedPerWeek == 0 \|\| strength.Count == 0 ? null : …`; ran StrengthProgressionTests | Done-when 2 (0-session gap is 0m), fix: StrengthProgression.cs:69 | caught: CalculateShouldShowTheZeroSessionGapAsZeroPercentNotMissing failed |
| E2 | WeeklyRollups.cs:93 → quality = Threshold only (intervals dropped); ran RollupsTests | Done-when 4, fix: WeeklyRollups.cs:93, brief falsifier (2) | caught: AdherenceShouldJudgeACustomTemplateAndSwitchOffZeroSlots failed |
| E3 | WeeklyRollups.cs:114 → `last <= reference`; ran full Analytics.Tests (639) | Done-when 4 / Amendment 2 "ending before today", fix: WeeklyRollups.cs:114 | escaped: suite green; no fixture has a week ending exactly on its today (golden ends 2026-12-06, real today 2026-12-17) |
| E4 | WeeklyRollups.cs:139 → `PlannedStrengthSessionsMin >= 0`; ran full Analytics.Tests | Done-when 4 / Amendment 2 "0 min never counts as met", fix: WeeklyRollups.cs:139 | escaped: suite green; no test sets the min to 0 (grep: none in Analytics/Component weekly+strength tests) |
| E5 | read RollupsController.cs:94-95 + grep weekly tests for a stored RunClassification | Done-when 4 "pass stored settings.Targets and settings.RunClassification", Amendment 1 | escaped: controller passes `null` in the settings slot, so /api/weekly judges long runs by the default Z2 ceilings (130 bpm / 5 min) while the export judges by the stored ones; no test passes a non-default RunClassification to the weekly endpoint |
| E6 | SettingsValidator.cs:229 → `value is < -1 or > 7`; ran SettingsValidatorTests | Done-when 1, fix: SettingsValidator.cs:229 | caught: the -1 InlineData cases failed (range error missing) |
| E7 | MarkdownReport.cs:151 → always `InProgress`; ran MarkdownReportTests | Done-when 5, fix: MarkdownReport.cs:151 | caught: RenderShouldPrintDoneOverPlannedStrengthAndTheTemplateColumn… failed |
| E9 | RollupsController.cs:94 → targets always null (read kept for the analyzer); ran WeeklyComponentTests | Done-when 4, fix: RollupsController.cs:94 | caught: 1 of 13 failed (the stored-template adherence test) |
| E10 | SettingsPage.tsx → deleted the `["strength"]`/`["weekly"]` invalidations; ran SettingsPage.test.tsx | Done-when 1 (invalidate without reprocess) | caught: "invalidates the strength and weekly queries…" failed |
| E11 | WeeklyRollupsView.tsx:78 → `if (true)` early in-progress; ran WeeklyRollupsView.test.tsx | Done-when 5, fix: WeeklyRollupsView.tsx:76-80 | caught: "shows strength done over planned and the template slots…" failed |
| E13 | WeeklyRollups.cs:85 → `today ?? new DateOnly(2099,1,1)`; ran full Analytics.Tests | fix: WeeklyRollups.cs:85 | equivalent: both production callers (RollupsController, ExportService) pass today; no test calls Calculate without it, so the fallback is unreachable in production |
| E14 | WeeklyRollups.cs:114 → drop the `== 7` length guard; ran RollupsTests | Done-when 4 / Amendment 2 complete-week rule, fix: WeeklyRollups.cs:114 | caught: AdherenceShouldLeaveClippedAndCurrentWeeksUnscored failed |
### Findings
1. `RollupsController.GetWeeklyAsync` passes `null` for `RunClassificationSettings`, so the API's weekly digest and
   adherence judge long runs by the default Z2 ceilings while `ExportService` judges by the stored ones — Done-when 4
   ("pass stored `settings.Targets` and `settings.RunClassification`") and Amendment 1 ("this row passes the stored
   run-classification settings") are not met — `sed -n '94,95p' src/Autonomics/Controllers/RollupsController.cs` shows
   `.Targets` only and `null` in the settings slot — smallest fix: read `settings.RunClassification` alongside
   `.Targets` and pass it, plus one component test storing a custom `z2MaxAvgHrBpm`/`z2MaxZ4Min` and pinning
   `compliantLongRuns`.
2. The Amendment 2 rule "the strength slot is active only when `PlannedStrengthSessionsMin` is above 0; a 0 minimum
   never counts as met" is unpinned: `WeeklyRollups.cs:139` mutated from `> 0` to `>= 0` keeps all 639 Analytics tests
   green — `dotnet test src/Autonomics.Analytics.Tests` with that mutation — smallest fix: a RollupsTests fact with
   `PlannedStrengthSessionsMin = 0` and 0+ sessions asserting the strength slot is absent from `SlotsTotal` and never
   met.
3. The Amendment 2 strictness "ending before today" is unpinned: `WeeklyRollups.cs:114` mutated from `last < reference`
   to `last <= reference` keeps the suite green because no fixture's week ends exactly on its today — same command as E3
   — smallest fix: extend `AdherenceShouldLeaveClippedAndCurrentWeeksUnscored` with a range whose last week ends on
   `today` and assert its adherence is null.
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/strength-desktop-light.png | Sessions card "26" with "of 38.6 planned (67.4%) · over 90 days" under it, Cadence "2.0 /wk" with "target 3 /wk"; 4-card grid kept | right: sublines sit under their own number, labels above, no overflow |
| pages.spec.ts/strength-mobile-light.png | same two sublines on the stacked 2-col mobile grid | right: sublines under their numbers, no clipping (montage scale) |
| pages.spec.ts/strength-desktop-dark.png | same cards in dark theme | right: sublines legible on surface, same positions (montage scale) |
| pages.spec.ts/strength-mobile-dark.png | same on mobile dark | right: same layout as mobile light (montage scale) |
| interactions.spec.ts/activity-strength-desktop-light.png | drawer gained the planned fields the strength fixture now carries | right: text renders inside the drawer, no overlap (montage scale) |
| interactions.spec.ts/activity-strength-mobile-light.png | same drawer on mobile | right: content fits the drawer width (montage scale) |
| pages.spec.ts/settings-desktop-light.png | new "Weekly template" card between Personal targets and Cadence lock: 4 labelled int fields 1/1/2/3 with help text; Planned Z2 card kept | right: label above each input, 4-col grid, help under its own field |
| pages.spec.ts/settings-desktop-dark.png | same card dark | right: fields and help legible, same grid (montage scale) |
| pages.spec.ts/settings-mobile-light.png | card stacks to 2 cols on mobile | right: labels above inputs, no overflow (montage scale) |
| pages.spec.ts/settings-mobile-dark.png | same dark | right: same as mobile light (montage scale) |
| pages.spec.ts/summary-desktop-light.png | Strength cell "1 / 3"…, new Template column "2/3" + "Q 1/1 · L 1/1 · S 1/2" sublines, clipped first row | right: headers align with their cells; note the fixture fabricates adherence for clipped weeks, which the API never sends (rendering-only) |
| pages.spec.ts/summary-desktop-dark.png | same table dark | right: column and subline legible, aligned (montage scale) |
### Outside the change
none
### Done-when
- Settings & validation (4 ints, defaults 1/1/2/3, 0..7, perWeek >= min, card, invalidate without reprocess) — met:
  SettingsValidatorTests + SettingsPage.test.tsx green in my worktree (346 / 187 tests), E6 and E10 red-prove the pins,
  `git diff --stat` shows SettingsController.cs untouched
- Strength range compliance (fields, formulas, 0-session 0m, controllers pass stored targets) — met:
  StrengthProgressionTests + StrengthComponentTests green, E1 red-proves the 0m trap; the StrengthController unwiring
  mutation itself I did not run (see Not reviewed)
- Strength page & Markdown (planned sublines, target /wk, empty-state gap, Planned line) — met:
  StrengthOverviewView.test green and shot judged above; MarkdownReportTests green
- Weekly template adherence & per-week strength (backend, controller passes Targets AND RunClassification, Amendment 2
  rules) — NOT met: finding 1 (RunClassification not passed by RollupsController); findings 2-3 leave two Amendment 2
  clauses unpinned
- Weekly rollup UI & Markdown (done/planned, Template column, in progress) — met: WeeklyRollupsView.test +
  MarkdownReportTests green, E7/E11 red-prove, summary shots judged above
- Wire contract & goldens — met: wireContract.test.ts green in my worktree, api-*.json and ExportMarkdown.md regenerated
  in the diff
- Red-first tests — met: claim's CS9035 build failure at BASE; every pin re-proved red by E1-E11 above
- Falsifier experiments (1) and (2) — met: E1 and E2, both red in my worktree
- Visual (`make visual` green, baselines listed) — met: 12 changed shots judged above; the playwright run itself I did
  not redo
- `make check` then `make check-task` — pending: check green at each commit per claim (not redone per skill); check-task
  runs after this round
### Observations
- The summary visual fixture fabricates `adherence` for clipped weeks, so the shot shows scored clipped weeks the
  production API never emits; rendering-only, but a future reader could mistake it for real behaviour.
- `dashboard/TrainingSnapshotView.test.tsx`, `dashboard/snapshot.test.ts` and `settings/SettingsPageRouteError.test.tsx`
  are touched outside the brief's Scope list; both are mechanical fixture additions of the new required fields
  (type-compat ripple of the same trap the brief lists).
- The Template subline prints planned targets of 0 as `Q n/0` when a slot is switched off; the brief only asks for the
  counts, so this is acceptable, just terse.
### Not reviewed
- Mutations I did not run at the round cap: StrengthController targets unwiring (E8, claim says red, component test pins
  it) and StrengthOverviewView planned-text removal (E12, claim says red).
- Added branches left unmutated at the cap: WeeklyRollups.cs:84 (`targets ??=`), :137/:138 (quality/long slot gates),
  :146 (`Z2ComplianceFlag is null` — covered in spirit by E2's sibling but not run), :148-152 (SlotsMet/SlotsTotal
  sums), StrengthProgression.cs:42 (`targets ??=`), SettingsValidator.cs:215-218 (cross-check range guard),
  MarkdownReport.cs:150 and :404, StrengthOverviewView.tsx planned ternaries, WeeklyRollupsView.tsx `overZ2 > 0`. A
  re-check round after the fixes should close these.
- Dark and mobile shots and the two activity shots judged at montage scale (old|new pairs), not full resolution; the
  three desktop light shots judged at native scale.
- `make check`, `make visual` and `make check-task` not re-run (skill forbids redoing gates the implementer runs).
- Worktree state for the re-check: `falsify-M4.59` is warm for .NET but its `src/Autonomics/ClientApp/node_modules` is a
  symlink the guard now blocks replacing (realpath leaves the boundary); the SPA mutations and vitest ran in the sibling
  `falsify-M4.59-spa`, which has a real cloned `node_modules`. The stamp (`check.py verdict`) FAILs on this round by
  design: 39 added production lines still need mutation rows and a NO-GO round has no `**CODE:** GO` line; a re-check
  round after the fixes must close both.

## Round 2 — 499a8fb1 (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I re-ran the three surviving round-1 mutations against the fix commits in my warm worktree, each
verified on disk and built before running; I expected the two new tests to turn red and the controller line to finally
be caught. The `<=` and `>= 0` mutations each failed exactly the new test that pins them, but unwiring the controller's
stored RunClassification (`stored?.RunClassification` → `null`) kept WeeklyComponentTests 13/13 and
ApiGoldenSnapshotTests 20/20 green: finding 1's code half is fixed, its pin half was never added.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E15 | `WeeklyRollups.cs:114` `last < reference` → `last <= reference`; built and ran the class by method name | Done-when 4 / Amendment 2 "ending before today", fix: WeeklyRollups.cs:114 | caught: `AdherenceShouldLeaveAWeekEndingOnTodayUnscored` failed (1/1) — finding 3's pin works |
| E16 | `WeeklyRollups.cs:139` `PlannedStrengthSessionsMin > 0` → `>= 0`; same run | Done-when 4 / Amendment 2 "0 min never met", fix: WeeklyRollups.cs:139 | caught: `AdherenceShouldSwitchTheStrengthSlotOffWhenTheMinimumIsZero` failed (1/1) — finding 2's pin works |
| E17 | `RollupsController.cs:97` `stored?.RunClassification` → `null`; ran WeeklyComponentTests + ApiGoldenSnapshotTests | Done-when 4 / Amendment 1, fix: RollupsController.cs:97 | escaped: 13/13 and 20/20 green; the only weekly fixture stores `RunClassification = "{}"` (`WeeklyComponentTests.cs:40`), which deserializes to the same defaults the `null` path uses, and no golden fixture stores a custom classification, so the stored limits still cannot be distinguished from the defaults through the endpoint |
### Findings
1. Finding 1 is only half closed: `RollupsController.cs:97` now passes `stored?.RunClassification`, but the line is
   unpinned — the same defect class as round-1 findings 2-3, and the round-1 smallest fix explicitly asked for the
   component test alongside the wiring —
   `dotnet test --project src/Autonomics.ComponentTests --filter-class Autonomics.ComponentTests.WeeklyComponentTests`
   with `stored?.RunClassification` mutated to `null` stays 13/13 green, as do the 20 golden snapshots — smallest fix:
   one `WeeklyComponentTests` case storing a custom `RunClassification` (e.g. a `z2MaxAvgHrBpm` below the fixture long
   run's avg HR) and pinning `compliantLongRuns` through `/api/weekly`.
### Outside the change
none
### Done-when
- Weekly template adherence & per-week strength (backend, controller passes Targets AND RunClassification, Amendment 2
  rules) — NOT met: the code passes both stored settings and both Amendment 2 rules are now pinned (E15, E16 red), but
  the RunClassification pass has no test that can fail (E17 escaped, finding 1)
- Settings & validation; strength range compliance; strength page & Markdown; weekly rollup UI & Markdown; wire contract
  & goldens; red-first tests; falsifier experiments (1) and (2); visual — met: unchanged by the fix diff (only
  `RollupsController.cs` and `RollupsTests.cs` moved), round-1 evidence stands (E1-E14)
- `make check` then `make check-task` — pending: claim reports `make check` GREEN at 499a8fb1 with 724 ComponentTests
  passed (not redone per skill); check-task runs after this round
### Observations
none
### Not reviewed
- The remaining stamp lines (the stamp wants 41; rounds 1-2 name ~14): `WeeklyRollups.cs:74-76` (signature defaults),
  `:84` (`targets ??=`), `:102` (training row), `:133-135` (quality/long/compliant counts), `:150-152` (SlotsMet sums);
  `StrengthProgression.cs:38,43`; `StrengthResponse.cs:39`; `SettingsValidator.cs:218-221` (perWeek >= min cross-check);
  `StrengthController.cs:23` (E8, claim says red); `MarkdownReport.cs:404`; `RollupsController.cs:31,94-96`; SPA
  `form.ts:100-104`, `StrengthOverviewView.tsx:27,38,45`, `WeeklyRollupsView.tsx:55,78` (E12 and the ternaries). The
  20-minute cap ran out after the three re-check mutations; each remaining file is a ~2-minute block mutation next
  round.
- First E3/E4 run looked green (48/48) because my own command restored the file before the test ran; re-applied,
  grep-verified on disk, explicitly built, and run by method name — the reds above are from that verified run.
- `make check`, `make visual` and `make check-task` not re-run (skill forbids redoing gates the implementer runs).
- No PNG changed in `a27052f1..499a8fb1`, so no baseline rows this round.

## Round 3 — 31ba2b89 (re-check of round 2)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I re-ran round 2's escaped E17 against the new component test and mutated every one of the 21 branch
lines the stamp still named; I expected every row to go red. The new test caught the controller unwiring exactly (1/14,
the Z2-ceiling assertion), and 12 more block mutations went red on pins that assert them — but the weekly-template parse
guard in `form.ts` survived both the form-view (13/13) and the page-level suite (65/65), even though the sibling Z2 and
cadence-lock fields each have an explicit "refuses an empty or fractional" test.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E18 | `RollupsController.cs:97` `stored?.RunClassification` → `null` (round 2's E17); ran WeeklyComponentTests at HEAD 14/14 green first, then mutated | fix: RollupsController.cs:97 (Done-when 4 / Amendment 1) | caught: `GetWeeklyShouldJudgeLongRunsByTheStoredZ2CeilingsAsync` failed 1/14 — the default 130 bpm ceiling makes the 120 bpm run compliant, so `(1,0,0,3)` breaks; finding 1's pin half is now real |
| E19 | `WeeklyRollups.cs:84` null-target default → `PlannedStrengthSessionsMin = 0`; ran RollupsTests | fix: WeeklyRollups.cs:84 | caught: 3 reds (full-week, non-compliant-long, base-recovery adherence — the default strength slot switched off); 45 green |
| E20 | `WeeklyRollups.cs:102` training window `a.Date >= first` → `>`; ran RollupsTests in the same run as E21, reds attribute per field | fix: WeeklyRollups.cs:102 | caught: 5 reds (empty-week-middle, 3 training tests, custom-template — the Monday run on `first` dropped); 40 green |
| E21 | `WeeklyRollups.cs:133-135` per-week window inverted to `s.Date < first \|\| s.Date > last` (complement) | fix: WeeklyRollups.cs:133-135 | caught: 3 adherence reds (in-week quality/long/compliant counts all 0 in single-week fixtures) |
| E22 | `WeeklyRollups.cs:150-153` SlotsMet `>=` → `>` in all three terms and SlotsTotal quality term flipped; ran RollupsTests | fix: WeeklyRollups.cs:150-153 | caught: 5 adherence reds (SlotsMet/SlotsTotal assertions); 43 green |
| E23 | `StrengthProgression.cs:43` null-target default → `PlannedStrengthSessionsPerWeek = 0`; ran StrengthProgressionTests | fix: StrengthProgression.cs:43 | caught: planned-vs-done and zero-session-gap tests red (compliance 20.0m/0m → null); 51 green |
| E24 | `SettingsValidator.cs:219-221` cross-check `<` → `>`; ran SettingsValidatorTests | fix: SettingsValidator.cs:219 | caught: 44 reds — the inverted comparison errors the valid default (3 > 2), and `ValidateShouldRejectAPlannedStrengthCountBelowTheMinimum` reds on its own |
| E25 | `MarkdownReport.cs:150` `PlannedStrengthSessions: > 0` → `> 99`; ran MarkdownReportTests | fix: MarkdownReport.cs:150 | caught: done-over-planned strength cell test red; 25 green |
| E26 | `MarkdownReport.cs:404` `PlannedSessionsPerWeek > 0` → `< 0`; ran MarkdownReportTests with E25 | fix: MarkdownReport.cs:404 | caught: Planned-vs-done summary-line test red (one red per mutation, attribution clean) |
| E27 | `StrengthController.cs:53` stored targets → always `null` (round 1's E8, claimed red, never run); ran StrengthComponentTests | fix: StrengthController.cs:53 | caught: `GetStrengthShouldJudgeTheRangeAgainstTheStoredWeeklyTemplateAsync` failed 1/9; 8 green |
| E28 | `form.ts:102` weekly-template parse `!Number.isInteger` → `!Number.isFinite`; ran SettingsFormView + StrengthOverviewView + WeeklyRollupsView, then SettingsPage.test.tsx separately with the mutation still on disk | fix: form.ts:100-104 | escaped: 13/13 and 65/65 green — no test types a fraction or blank into a weekly-template field; the "Enter a whole number"/"Required" pins at SettingsPage.test.tsx:263-290 target the Z2 ceiling and cadence-lock fields only |
| E29 | `StrengthOverviewView.tsx:22` `planned` flag `> 0` → `> 99` (gates the ternaries at 27, 38, 45); ran StrengthOverviewView.test.tsx | fix: StrengthOverviewView.tsx:27 | caught: Sessions-card planned text and Cadence target red (2 of 9) |
| E30 | same E29 flip, this row for the Sessions-card subline | fix: StrengthOverviewView.tsx:38 | caught: "shows done against the plan on the Sessions card…" red in the E29 run |
| E31 | same E29 flip, this row for the empty-state gap | fix: StrengthOverviewView.tsx:45 | caught: "shows the planned gap in the empty state when a plan exists" red in the E29 run |
| E32 | `WeeklyRollupsView.tsx:55` `plannedStrengthSessions > 0` → `> 99`; ran WeeklyRollupsView.test.tsx with E33 | fix: WeeklyRollupsView.tsx:55 | caught: test asserts `cells(row)[8]` is exactly `"2 / 3"` — red |
| E33 | `WeeklyRollupsView.tsx:86` subline `L ${compliantLongRuns}/${longRuns}` → `L ${longRuns}/${longRuns}` | fix: WeeklyRollupsView.tsx:86 | caught: same test asserts `cells(row)[9]` is `"3/3 Q 1/1 · L 1/2 (+1 over Z2) · S 2/2"` — the two lines are distinguished by separate assertions |
### Findings
1. The weekly-template parse block this diff adds to `form.ts` has an unpinned guard: `!Number.isInteger` →
   `!Number.isFinite` at :102 keeps both SPA suites green, so a fractional `plannedStrengthSessionsPerWeek` would be
   accepted client-side, while the Z2 and cadence-lock sibling groups each ship an explicit "refuses an empty or
   fractional … and sends nothing" test — `npx vitest run src/settings/SettingsPage.test.tsx` with the mutation on disk
   is 65/65 green — smallest fix: mirror the Z2 test in `SettingsPage.test.tsx` for a weekly field (clear
   `plannedStrengthSessionsPerWeek` → "Required" + `puts()` empty; type `12.5` → "Enter a whole number" + `puts()`
   empty).
### Outside the change
none
### Done-when
- Weekly template adherence & per-week strength (backend, controller passes Targets AND RunClassification, Amendment 2
  rules) — met: E18 red-proves the stored RunClassification reaches `/api/weekly` (round 2's only blocker), E19-E22 pin
  the defaults, windows and slot arithmetic, E15/E16 (round 2) pin both Amendment 2 rules
- Strength range compliance (backend & API) — met: E23 pins the null-target default, E27 pins the controller's
  stored-targets pass (round 1's E8 claim, now verified)
- Weekly rollup UI & Markdown, strength page & Markdown — met: E25/E26 pin both Markdown cells, E29-E31 pin the three
  planned ternaries, E32/E33 pin the done/planned suffix and Template subline
- Settings & validation — met: E24 pins the perWeek >= min cross-check, E6/E10 (round 1) the range checks and
  invalidation; the client whole-number guard gap is finding 1, a line beyond the clause's named validation
- All other items (models, wire contract & goldens, red-first tests, falsifier experiments 1-2, visual baselines) — met:
  unchanged since rounds 1-2, whose evidence stands; no PNG changed in 499a8fb1..31ba2b89
- `make check` then `make check-task` — pending: claim reports `make check` GREEN at 31ba2b89 (not redone per skill);
  check-task runs after a GO
### Observations
none
### Not reviewed
- None new: every branch line the stamp names since 489eabd now has a row this round or rounds 1-2, except
  `form.ts:100-104`, whose row (E28) is `escaped` and therefore does not count for coverage — finding 1's test closes it
  in round 4.
- `make check`, `make visual` and `make check-task` not re-run (skill forbids redoing gates the implementer runs).

## Round 4 — 1ae0d558 (re-check of round 3)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran round 3's E28 mutation, `!Number.isInteger` → `!Number.isFinite` at `form.ts:102`, against the
weekly-template pin 4910053 adds; I expected the new test to go red; it did — 1 of 66, 12.5 accepted and no "Enter a
whole number" — and killing the `text === ""` branch instead reddens the same test on its Required half, so both halves
of the pin fail for the right reason.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E34 | `form.ts:102` `!Number.isInteger` → `!Number.isFinite` (round 3's E28 re-run); SettingsPage.test.tsx 66/66 green at HEAD first, mutation grep-verified on disk | fix: form.ts:100-104 | caught: the new "refuses an empty or fractional weekly-template count and sends nothing" failed 1/66 — "Unable to find … Enter a whole number" once 12.5 is accepted; 65 stay green |
| E35 | `form.ts:100` `text === ""` → `text === " "` (empty branch dead; blank parses as 0 and passes isInteger); same run | fix: form.ts:100-101 | caught: the same test red on its Required half (1/66, 70ms — the description check fails before the 12.5 step); 65 stay green |
### Findings
none
### Outside the change
none
### Done-when
- Settings & validation (4 ints, defaults 1/1/2/3, 0..7, perWeek >= min, weekly-template card, client whole-number and
  Required guard, invalidate without reprocess) — met: E6/E10/E24 (rounds 1, 3) and now E34/E35 red-prove the client
  guard on both halves; round 3's finding 1 is closed
- Weekly template adherence & per-week strength (backend, controller passes Targets AND RunClassification, Amendment 2
  rules) — met: E15-E18 and E19-E22 red-prove every clause (rounds 2-3); the fix diff touches only
  SettingsPage.test.tsx, so that evidence stands
- Strength range compliance, strength page & Markdown, weekly rollup UI & Markdown — met: E1, E23-E27, E29-E33 (rounds
  1, 3); unchanged this round
- Models, wire contract & goldens, red-first tests, falsifier experiments (1) and (2), visual baselines — met: rounds
  1-3 evidence stands; no PNG changed since the 12 baselines were judged `right:` in round 1
- `make check` then `make check-task` — pending: claim reports `make check` GREEN at 1ae0d558 with SettingsPage.test.tsx
  66 passed, matching my own 66/66 green run in the worktree (not redone per skill); check-task and the report run
  after this GO
### Observations
none
### Not reviewed
none new: the fix diff touches only `SettingsPage.test.tsx`, so rounds 1-3's .NET and SPA evidence stands; `make check`
and `make visual` not re-run (the skill forbids redoing gates the implementer runs).
