# M4.64 — falsifier

## Round 1 — bbae9948 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I neutered each branch the diff adds in my scratch worktree
(`/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.64`, built from the physical path, no analyzer noise) and ran
the suite that owns each branch: the deload branch (`deload = false`) turned 3 `ReadinessThrottleTests` red; the overlap
guard (`!first`→`first`) turned `ValidateShouldRejectOverlappingBlocks` red; four resolver mutations turned 4
`TrainingCalendarTests` red; the validator name/reversed-range/wave mutations turned 4 validator tests red. One mutation
survived: replacing the overlap sweep's running-max ternary with a plain `latestEnd = block.EndDate` left all 65
validator tests green, although a block contained in an earlier, longer block then escapes the overlap check — the
production line is right, the suite cannot see a regression of it.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `ReadinessThrottle.cs:141` `var deload = calendarDay is { WeekType: Deload }` → `var deload = false`, which also neuters the calendar argument at `:88` and the three deload-dependent directive outputs at `:145`, `:176-182`; ran `dotnet test src/Autonomics.Analytics.Tests --filter-class '*ReadinessThrottleTests*'` | Done-when 5 (throttle deload), fix: ReadinessThrottle.cs:88; ReadinessThrottle.cs:141; ReadinessThrottle.cs:145; ReadinessThrottle.cs:176-182 | caught: 3 red — `DeloadWeekShouldReplaceTheGreenStrengthGuidance`, `DeloadWeekShouldKeepTheHoldReasonsAlongsideTheDeloadGuidance`, `DeloadWeekShouldSoftenTheRedDirective`; 59 green |
| E2 | `SettingsValidator.cs:261` `if (!first && block.StartDate <= latestEnd)` → `if (first && …)`, ran `dotnet test src/Autonomics.Tests --filter-class '*SettingsValidatorTests*'` | Done-when 2 (non-overlapping blocks), fix: SettingsValidator.cs:261 | caught: `ValidateShouldRejectOverlappingBlocks` red; 64 green |
| E3 | `TrainingCalendar.cs` four mutations at once: drop `\|\| date > block.EndDate` (`:32`), `block.WaveWeeks ?? DefaultWave` → `DefaultWave` (`:38`), `wave[(weekNumber - 1) % wave.Count]` → `wave[weekNumber % wave.Count]` (`:44`), `is < 0` → `is <= 0` (`:46`), ran `'*TrainingCalendarTests*'` | Done-when 3 (resolver), fix: TrainingCalendar.cs:32; TrainingCalendar.cs:37-39; TrainingCalendar.cs:44; TrainingCalendar.cs:46 | caught: 4 red, one per dedicated test — `ResolveShouldReturnNullWithoutACoveringBlock`, `ResolveShouldUseTheBlocksOwnWave`, `ResolveShouldNumberWeeksFromTheBlockStartOverTheDefaultWave`, `ResolveShouldCountTheRetestDateDownToTheDayAndNullItAfter` |
| E4 | `SettingsValidator.cs` batch: name-empty (`:206`), reversed-range (`:219`), wave-empty (`:238`), wave-undefined (`:246`), `latestEnd = latestEnd < block.EndDate ? block.EndDate : latestEnd` → `latestEnd = block.EndDate` (`:266`), same run as E2 | Done-when 2, fix: SettingsValidator.cs:206; SettingsValidator.cs:219; SettingsValidator.cs:238; SettingsValidator.cs:246 | caught: 4 red — `ValidateShouldRejectABlockWithAnEmptyOrOverlongName` ("" and "   " cases), `ValidateShouldRejectAReversedBlockRangeAndADateOutsideTheBounds`, `ValidateShouldRejectAnEmptyOversizedOrUnknownWave` |
| E5 | same batch's `:266` running-max → `latestEnd = block.EndDate` | fix: SettingsValidator.cs:266 | escaped: `ValidateShouldRejectOverlappingBlocks` and all 64 others stayed green; counterexample [Jan1–Dec31 2026, Feb1–Feb28, Nov1–Nov30] — the contained Feb block ends the sweep's memory, so Nov escapes the Jan block it sits inside |
| E6 | batch of null-block (:200), name-length (:210), retest-bounds (:226), retest-inside (:230), wave-oversized (:242), overlap-filter (:254) with `if (false)` / `else if (false)` hunks | fix: SettingsValidator.cs:200,210,226,230,242,254 | not run: the constant-false bodies are unreachable-code warnings the test build refuses, so the suite never executed (65/65 green on the unmutated re-run proves the mutation was not in the binary); left unproven, see Not reviewed |
| E7 | read `TrainingCalendarTests.cs` boundaries (week wrap day 56 → week 9 build, retest 0-on-day / null-after, single-day block) against `TrainingCalendar.cs` | Done-when 3 | caught: the four resolver mutations of E3 each bite exactly these boundaries; no re-derivation needed |

### Findings
1. The overlap sweep's running-max ternary is untested: `latestEnd = block.EndDate` survives the whole validator suite
   although it lets a block contained in an earlier, longer block slip through —
   `dotnet test src/Autonomics.Tests --filter-class '*SettingsValidatorTests*'` stays 65/65 with the mutation (E5).
   Smallest fix: add one 3-block case to `SettingsValidatorTests`, e.g. blocks [2026-01-01..2026-12-31,
   2026-02-01..2026-02-28, 2026-11-01..2026-11-30], asserting overlap errors on `blocks[1].startDate` and
   `blocks[2].startDate`.

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/dashboard-desktop-dark.png | dashboard under the seeded calendar: green Condition banner, throttle strip, cards; calendar chip in the banner row | right: layout intact, badge a muted pill, labels with their fields |
| pages.spec.ts/dashboard-desktop-light.png | same page, light; old-vs-new side by side in my compare sheet | right: only the calendar chip/badge added, nothing shifted |
| pages.spec.ts/dashboard-mobile-dark.png | mobile column, single column stack | right: card and strip stack in order, no overflow |
| pages.spec.ts/dashboard-mobile-light.png | mobile column, light | right: same stack, badge legible |
| pages.spec.ts/settings-desktop-dark.png | settings form, dark | right: form rows aligned, unchanged sections untouched |
| pages.spec.ts/settings-desktop-light.png | new "Training calendar" section with block editor rows above "Import into classes"; old shot lacks it | right: section present with its hint text, rows aligned, no solid brand fill |
| pages.spec.ts/summary-desktop-dark.png | new "Training" strip: "Spring base" card, week number + type badge, re-test date line | right: label above value per card, badge a pill, countdown on its own line |
| pages.spec.ts/summary-desktop-light.png | same, light; compare sheet old-vs-new shows the strip is the only addition | right: nothing else moved |
| pages.spec.ts/summary-mobile-dark.png | mobile summary with the Training card in the stack | right: card full width, re-test line not clipped |
| pages.spec.ts/summary-mobile-light.png | mobile summary, light | right: same |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | no-data dashboard, Condition Unknown banner | right: calendar chip renders with the unknown state, no false directive |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | same, light | right |
| scenarios.spec.ts/empty-dashboard-mobile-dark.png | mobile empty | right |
| scenarios.spec.ts/empty-dashboard-mobile-light.png | mobile empty, light | right |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | expired-Garmin dashboard, Condition Green banner + deload-week directive text on the strip | right: directive text present, banner and strip aligned |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | same, light | right |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | mobile expired | right |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | mobile expired, light | right |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | red-day dashboard: Condition Red banner, red strip cells | right: red state reads as tint/ring, not a brand block |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | same, light | right |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | mobile red | right |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | mobile red, light | right |
| interactions.spec.ts/garmin-login-desktop-light.png | login modal over a dimmed dashboard; compare sheet old-vs-new | right: modal unchanged; the only delta is the calendar chip/card behind the dim |
| interactions.spec.ts/garmin-login-mobile-light.png | mobile login modal | right: same dimmed delta |
| interactions.spec.ts/strip-day-tags-desktop-light.png | dashboard with the day-tag strip open | right: strip and cards unchanged by the calendar |
| interactions.spec.ts/strip-day-tags-mobile-light.png | mobile strip open | right |
| interactions.spec.ts/sync-details-desktop-light.png | "Last sync" modal over the dashboard | right: modal intact, card row behind unchanged in layout |
| interactions.spec.ts/sync-details-mobile-light.png | mobile sync modal | right |

### Outside the change
none

### Done-when
- Decisions D1–D2 answered and followed — met: Amendment fixes D1 Option A (per-block wave/retest, default 8-week wave)
  and D2 Option A (replace the strength clause); `TrainingCalendar.DefaultWave` and the three deload directive constants
  match the Amendment text verbatim.
- Settings storage & validation — met: `db/migrations/20261217020000_settings_training_calendar.sql` adds
  `training_calendar jsonb NOT NULL DEFAULT '{}'::jsonb`; `SettingsDto.TrainingCalendar`; validator rules proven by
  E2/E4; `SettingsController.PutAsync` reprocesses only on `RunClassification` changes (`RollupsController.cs` untouched
  controller, condition read at `SettingsController.cs:77-84`), so saving the calendar never reprocesses.
- Calendar resolver — met: `TrainingCalendar.cs` 1-based weeks, `(weekNumber - 1) % wave.Count`, `?? DefaultWave`, null
  when uncovered; E3/E7.
- Summary integration — met: `SummaryResponse.TrainingCalendar`,
  `Calculate(..., TrainingCalendarSettings? calendar = null)` resolved on `to`, `RollupsController` passes
  `settings?.TrainingCalendar`; `ExportService` not in the diff.
- Throttle integration — met: `ThrottleDayDto.TrainingCalendar`, optional calendar ctor, deload directives per D2 Option
  A, `ThrottleService` passes `allSettings.TrainingCalendar`; E1; `Unknown` stays null
  (`UnknownDayShouldStayNullOnADeloadWeek…`).
- SPA & wire contract — met: `types.ts`/`wireContract.json`/`wireContract.test.ts` additive with the four-value enum;
  `SummaryCardsView` Training card, `ThrottleCardView` week badge, `TrainingCalendarEditorView`, `SettingsPage`
  invalidates `["summary"]` plus the existing `queryKeys.throttle()` and saves `trainingCalendar` on every PUT;
  baselines judged above.
- Red-first tests — met: claim records CS0103 and assertion-count failures pre-implementation; the new tests reference
  only new API, and E1/E2/E3/E4 show they bite at HEAD (not re-run at BASE).
- Falsifier experiment — met: this round, E1 and E2 both red as the brief promises.
- Amendment 1 (seeder) — met: `AppSettingsTable.Sections`/staging/insert and `AppSettingsSyncTable.RowsSql` carry
  `training_calendar`; `ArchiveBuilder` and `SettingsComponentTests` cover it (Seeder.ComponentTests green per claim).
- Amendment 2 (wave/retest semantics) — met: empty `waveWeeks` is a 400 (`SettingsValidator.cs:238`, test proven
  red-able by E4 family); `DaysUntilRetest` is retest minus the resolved day, 0 on the day, null after, never the clock
  (`TrainingCalendar.cs:39,46`, `SummaryCalculator` resolves on `to`); retest bounded inside the block and 1900–2200;
  baselines accepted in their own `tests:` commit `ef895f1`.
- Visual — met: 28 changed shots judged above, all right; `make visual` 86 passed per claim (not re-run here).
- `make check` then `make check-task` green — pending: check-task and the report run after this round's NO-GO is fixed
  and re-checked.

### Observations
- Block names are validated on their trimmed length but stored and shown untrimmed (`SettingsValidator.cs:206-213`
  checks `block.Name.Trim().Length`, never writes a trimmed value back); the brief's "non-empty, trimmed, <= 80" reads
  either way, so this is informational only.

### Not reviewed
- The six validator lines of E6 (null-block `:200`, name-length `:210`, retest-bounds `:226`, retest-inside `:230`,
  wave-oversized `:242`, overlap-filter `:254`): my `if (false)` / `else if (false)` mutations made the test build fail
  on unreachable bodies, so they went unproven; rerun with `&& false`-style hunks (`if (block is null && false)` etc.)
  and `dotnet test src/Autonomics.Tests --filter-class '*SettingsValidatorTests*'` to close them.
- `check.py verdict --base 167c079f` still FAILs on branch-row coverage (80 unnamed added branch lines, mostly the SPA
  TSX guards and the seeder/storage lines this round's cap left unmutated). This round is CODE NO-GO, so no stamp is
  possible on it anyway; the recheck round (warm worktree, fresh cap) must name every remaining line —
  `tools/check.py`'s `branch_lines` lists them — and the E6 hunks above.
- SPA vitest suite (claim 1326/0), `make visual` (claim 86), and red-first at BASE (claim's record) were taken from the
  claim, not re-run.

## Round 2 — d3ae2c2a (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-applied the one experiment that found a defect in round 1: in my scratch worktree at d3ae2c2 I
replaced the overlap sweep's running-max ternary with a plain `latestEnd = block.EndDate` and ran the validator
suite. The fix commit's new test went red while 65 others stayed green; the unmutated control was 66/66, so the
test kills the mutation that survived round 1. The diff since bbae994 is that one test and nothing else.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E8 | unmutated control run of `'*SettingsValidatorTests*'` (66/66), then `latestEnd = latestEnd < block.EndDate ? block.EndDate : latestEnd` → `latestEnd = block.EndDate` at SettingsValidator.cs:266 in my scratch worktree, same run, then `git restore` | fix: SettingsValidator.cs:266 | caught: `ValidateShouldRejectABlockContainedInAnEarlierLongerBlock` red at SettingsValidatorTests.cs:372, 65 of 66 green; the round-1 escape is pinned |
| E9 | `git diff --stat bbae994..d3ae2c2` and the full diff in the lane, plus `git status --porcelain` before and after the E8 mutation and its restore | fix: SettingsValidatorTests.cs:372 | equivalent: the fix commit adds only the 15-line test and no production line, so no branch is new since round 1; the worktree is clean after restore |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/strip-day-tags-mobile-light.png | mobile, day-tag strip open over the dashboard | right: strip and cards stack in one column, tags legible; bytes unchanged since round 1's pixel look |
| interactions.spec.ts/sync-details-mobile-light.png | mobile, "Last sync" modal over a dimmed dashboard | right: modal intact, card row behind unchanged; bytes unchanged since round 1's pixel look |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | no-data dashboard, light, Condition Unknown banner | right: calendar chip renders with the unknown state, no false directive; bytes unchanged since round 1's pixel look |
| scenarios.spec.ts/empty-dashboard-mobile-dark.png | mobile no-data dashboard, dark | right: single column, unknown banner muted; bytes unchanged since round 1's pixel look |
| scenarios.spec.ts/empty-dashboard-mobile-light.png | mobile no-data dashboard, light | right: re-looked this round: single column, Unknown banner a muted tint, "No data" placeholders with em-dashes, no clipping |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | expired-Garmin dashboard, light | right: directive text present, banner and strip aligned; bytes unchanged since round 1's pixel look |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-dark.png | mobile expired-Garmin dashboard, dark | right: directive on the strip, stack in order; bytes unchanged since round 1's pixel look |
| scenarios.spec.ts/garmin-expired-dashboard-mobile-light.png | mobile expired-Garmin dashboard, light | right: same stack, directive legible; bytes unchanged since round 1's pixel look |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | red-day dashboard, light | right: red state reads as tint/ring, not a brand block; bytes unchanged since round 1's pixel look |
| scenarios.spec.ts/red-day-dashboard-mobile-dark.png | mobile red-day dashboard, dark | right: re-looked this round: Condition Red banner a dark-red tint with ring and icon, labels with their fields, strip legend below |
| scenarios.spec.ts/red-day-dashboard-mobile-light.png | mobile red-day dashboard, light | right: same tint/ring red state in the light column; bytes unchanged since round 1's pixel look |

### Outside the change
none

### Done-when
- Decisions D1–D2 answered and followed — met: round 1; the only change since is the new test, so the evidence stands
- Settings storage & validation — met: round 1 E2/E4 plus this round's E8, which kills the running-max escape the
  validator still had
- Calendar resolver — met: round 1 E3/E7
- Summary integration — met: round 1
- Throttle integration — met: round 1 E1
- SPA & wire contract — met: round 1; baselines re-judged above
- Red-first tests — met: round 1 claim record and E1–E4
- Falsifier experiment — met: round 1 E1/E2; round 2 E8
- Amendment 1 (seeder) — met: round 1
- Amendment 2 (wave/retest semantics) — met: round 1
- Visual — met: round 1's 28 shots; the 11 rows above restate `right:` reasons for cells round 1 left bare;
  `make visual` 86 per claim
- `make check` then `make check-task` green — pending: check-task and the report run after this GO

### Observations
none

### Not reviewed
- 42 added production branch lines still have no caught or equivalent row: ReadinessThrottle.cs:176,178,182;
  TrainingCalendar.cs:25; SettingsPage.tsx:115,168,174; TrainingCalendarEditorView.tsx:17,24,37,39,41,46,61,79;
  form.ts:154; trainingCalendar.ts:25,33,58,70,80,85,94,102,107,120,126; SummaryCardsView.tsx:75,78,99,113,114;
  ThrottleCardView.tsx:159; RollupsController.cs:65; SettingsValidator.cs:200,210,224,226,230,242,254,273.
  `check.py verdict` prints the same list; each needs a mutation run in its owning suite (Analytics.Tests,
  Autonomics.Tests, ClientApp vitest), one row per line or span of at most 6 lines
- SettingsValidator.cs:254 and RollupsController.cs:65 may be uncatchable by existing tests; if a mutation there
  stays green that is a tests NO-GO needing a new test, not a waiver
- SPA vitest (claim 1326/0), `make visual` (claim 86) and red-first at BASE were taken from the claim, not re-run
  (round 1 too)

## Round 3 — d0a37f7e (re-check of round 2)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated all 42 branch lines round 2 left unreviewed, in my worktree at d0a37f7e, one attribution per
row (each mutation in a run whose reds it alone explains). 40 turned their owning suite red or are compiler/definition
pins; two survived: `TrainingCalendar.cs:25` (no test passes a null calendar, so the null→null contract is unpinned —
50/50 RollupsTests and 62/62 ReadinessThrottleTests stayed green with the branch returning an empty DTO) and
`trainingCalendar.ts:107` (no test types any non-empty wave, so the unknown-token error is unreachable from tests).
The diff since d3ae2c2a is the three new validator tests only; they bite (E18-E20).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E10 | batch of six validator mutations plus the throttle's cleared-day gate, ran `dotnet test src/Autonomics.Tests --filter-class '*SettingsValidatorTests*'` (11 red/58) and `'*ReadinessThrottleTests*'` (13 red/49) | fix: SettingsValidator.cs:210; fix: ReadinessThrottle.cs:176 | caught: `ValidateShouldRejectABlockWithAnEmptyOrOverlongName` 81-char case red and every valid-name test gained a spurious name error (`>` → `<` at :210); cleared-day throttle tests received hold-interval text and hold-day tests the cleared text (`== 0` → `> 0` at :176) |
| E11 | `block.RetestDate is { } retest` → `is not null and { } retest` in the same E10 run | fix: SettingsValidator.cs:224 | equivalent: a property pattern on a nullable value type is by definition not-null and the `and` form designates the same variable; no failure in the run is attributable to it — all 11 reds are explained by E10/E12-E15 |
| E12 | `if (!InBounds(retest))` → `if (InBounds(retest))` in the E10 run | fix: SettingsValidator.cs:226 | caught: `ValidateShouldRejectAReversedBlockRangeAndADateOutsideTheBounds` red (badRetest 2201 lost its bounds message) and `ValidateShouldAcceptAValidCalendarWithDefaultCustomOrAdjacentBlocks` red (the custom valid retest gained one) |
| E13 | `retest < block.StartDate \|\| retest > block.EndDate` → `&&` in the E10 run | fix: SettingsValidator.cs:230 | caught: `ValidateShouldRejectARetestDateOutsideItsBlock` red — both the before and after cases lost "Must lie inside the block." |
| E14 | `wave is { Count: > MaxWaveWeekCount }` → `Count: > 1` in the E10 run | fix: SettingsValidator.cs:242 | caught: `ValidateShouldAcceptAValidCalendarWithDefaultCustomOrAdjacentBlocks` red — the 2-entry custom wave gained "Must have at most 52 entries." |
| E15 | `if (!InBounds(date))` → `if (InBounds(date))` in CheckBlockYear, E10 run | fix: SettingsValidator.cs:273 | caught: tooEarly (1899-03-02) lost its bounds error in `ValidateShouldRejectAReversedBlockRangeAndADateOutsideTheBounds`; every default-block test gained a spurious bounds error |
| E16 | cleared-ternary flip `deload ? GreenDeloadClearedDirective : GreenClearedDirective` swapped, ran `'*ReadinessThrottleTests*'` (13 red/49) | fix: ReadinessThrottle.cs:178 | caught: `DeloadWeekShouldReplaceTheGreenStrengthGuidance` red (deload cleared day got the non-deload text) and `NonDeloadWeekShouldKeepTheDirectivesVerbatimAndCarryTheCalendar` red |
| E17 | hold-ternary flip at the same run: deload and non-deload strings swapped | fix: ReadinessThrottle.cs:182 | caught: `DeloadWeekShouldKeepTheHoldReasonsAlongsideTheDeloadGuidance` red and every non-deload hold test red |
| E18 | one line mutation of the overlap filter dropping `InBounds(entry.Block.StartDate) &&`, `InBounds(entry.Block.EndDate) &&` and `>=`→`>` at once, ran the validator suite (3 red/66) | fix: SettingsValidator.cs:254 | caught: `ValidateShouldNotLetARefusedStartDateOverlapALaterBlock` red — with the start guard gone the refused-start block re-enters the sweep; each of the three terms is isolated by its own test (E19, E20) |
| E19 | same E18 line, refusing the single-day test: `EndDate >= StartDate` → `>` | fix: SettingsValidator.cs:254 | caught: `ValidateShouldRejectASingleDayBlockInsideAnEarlierBlock` red — the single-day block drops out of the sweep |
| E20 | same E18 line, refusing the refused-end test: end-term `InBounds` dropped | fix: SettingsValidator.cs:254 | caught: `ValidateShouldNotLetARefusedEndDateOverlapALaterBlock` red — the refused-end block re-enters the sweep |
| E21 | `RollupsController.cs:65` `_settings is null ? null : await _settings.GetAsync(...)` → `is not null ? null : await _settings!.GetAsync(...)`, ran `'*SummaryComponentTests*'` (2 red/9) | fix: RollupsController.cs:65 | caught: `GetSummaryShouldCarryTheTrainingCalendarWeekOfTheRangeEndAsync` and `GetSummaryShouldCarryNoTrainingCalendarWhenNoBlockCoversTheRangeAsync` red |
| E22 | `TrainingCalendar.cs` null-settings branch body `return null;` → an empty `TrainingCalendarDayDto`, ran `'*RollupsTests*'` (50/50 green) and `'*ReadinessThrottleTests*'` (62/62 green) | fix: TrainingCalendar.cs:25 | escaped: no test passes a null calendar — every summary and throttle test either supplies one or omits the argument without asserting the result; the null→null contract the brief's resolver clause states is unpinned |
| E23 | `SettingsValidator.cs:200` `if (block is null)` → `is not null` never compiled (CS8602 at :206 — flow analysis pins the guard); the guard's message → "Must be present." instead, ran the validator suite (1 red/68) | fix: SettingsValidator.cs:200-204 | caught: `ValidateShouldRejectANullBlock` red on the message; the inverted-guard form is refused by the compiler, so the branch cannot be silently weakened |
| E24 | `SettingsPage.tsx:115` `calendarDraft ?? toCalendarDrafts(...)` → drop `calendarDraft ??` (SPA1 run), then → `calendarDraft ?? []` (HG run) | fix: SettingsPage.tsx:115 | caught: SPA1 — the Save bar never appeared (`calendarPristine` stayed true, click timed out) in "saves the edited blocks..." and "shows a calendar 400..."; HG — "saves the edited blocks..." and "keeps the stored blocks..." red at `findByLabelText("Name (1)")` |
| E25 | `SettingsPage.tsx:168` drop `\|\| "errors" in parsedCalendar`, ran SettingsPage tests (D run) | fix: SettingsPage.tsx:168 | caught: "refuses a blank block row..." 73ms — the guard passed, errors were cleared and the Name (1) Required description was absent |
| E26 | `SettingsPage.tsx:174` drop the `parsedCalendar.errors` spread, ran SettingsPage tests (F run) | fix: SettingsPage.tsx:174 | caught: "refuses a blank block row..." 112ms — save still blocked but Name (1) Required absent |
| E27 | `TrainingCalendarEditorView.tsx:17` update-map ternary `at === index ? {...draft, [field]: value} : draft` swapped (D run) | fix: TrainingCalendarEditorView.tsx:17 | caught: "edits a block row in place..." — `onChange` got the untouched row updated and the edited row stale |
| E28 | `TrainingCalendarEditorView.tsx:24` help ternary `extra?.help === undefined ? null : id-help` swapped (C run) | fix: TrainingCalendarEditorView.tsx:24 | caught: "documents the wave and the re-test semantics" — the wave help id left `aria-describedby`, accessible description absent |
| E29 | `TrainingCalendarEditorView.tsx:37` `describedBy === "" ? undefined : describedBy` swapped (E' run) | fix: TrainingCalendarEditorView.tsx:37 | caught: "marks the field a server error names" and "documents..." — the attribute dropped on non-empty describedBy |
| E30 | `TrainingCalendarEditorView.tsx:39` border ternary swapped (B run) | fix: TrainingCalendarEditorView.tsx:39 | caught: "shows a calendar 400 on the block input it names" — Start (1) lost `border-bad` (asserted at SettingsPage.test.tsx:1328) |
| E31 | `TrainingCalendarEditorView.tsx:41` `extra?.help !== undefined` → `=== undefined` (SPA1 run) | fix: TrainingCalendarEditorView.tsx:41 | caught: every editor test that renders a field crashed — the help paragraph renders with `extra` undefined and `extra.help` throws |
| E32 | `TrainingCalendarEditorView.tsx:46` `error !== undefined` → `=== undefined` (D run, clean of E31) | fix: TrainingCalendarEditorView.tsx:46 | caught: "marks the field a server error names" — the error paragraph hidden, accessible description absent |
| E33 | `TrainingCalendarEditorView.tsx:61` `blocks.length > 0` → `=== 0` (A run) | fix: TrainingCalendarEditorView.tsx:61 | caught: "adds and removes rows, keeping the empty hint in step" — listitem count 0 after two Adds |
| E34 | `TrainingCalendarEditorView.tsx:79` `blocks.length === 0` → `!== 0` (A run) | fix: TrainingCalendarEditorView.tsx:79 | caught: "hints at the missing block until one is configured" — the empty-state hint absent with zero blocks |
| E35 | `form.ts:154` drop `?? matchCalendarPath(bare, calendarCount)` (D run) | fix: form.ts:154 | caught: "shows a calendar 400 on the block input it names" — the calendar key fell to `others`, Start (1) description absent |
| E36 | `trainingCalendar.ts:25` `text()` non-null branch → trailing space (B run) | fix: trainingCalendar.ts:25 | caught: "edits a block row in place..." — Re-test (1) value "2026-04-12 " ≠ "2026-04-12" |
| E37 | `trainingCalendar.ts:33` `join(", ")` → `join(",")` (C run) | fix: trainingCalendar.ts:33 | caught: "edits a block row in place..." — Wave weeks (1) "build,deload" ≠ "build, deload" |
| E38 | `trainingCalendar.ts:58` `Object.keys(errors).length > 0` → `>= 0` (C run) | fix: trainingCalendar.ts:58 | caught: ~11 save tests timed out — every save blocked on an empty error set, "Settings saved" never appeared |
| E39 | `trainingCalendar.ts:70` parseName `trimmed === ""` → `!== ""` (SPA1 run) | fix: trainingCalendar.ts:70 | caught: "refuses a blank block row..." red (blank name accepted) and every valid save blocked by a Required on a real name |
| E40 | `trainingCalendar.ts:80` parseDay `trimmed === ""` → `!== ""` (HG run) | fix: trainingCalendar.ts:80 | caught: "refuses a blank block row..." 129ms — Start (1) Required absent |
| E41 | `trainingCalendar.ts:85` `!isoDay.test(trimmed)` → `isoDay.test(trimmed)` (F run) | fix: trainingCalendar.ts:85 | caught: "saves the edited blocks..." and "keeps the stored blocks..." — valid dates rejected "Enter a date", saves blocked |
| E42 | `trainingCalendar.ts:94` `value.trim() === "" ? null : parseDay(...)` → `!== ""` (B run) | fix: trainingCalendar.ts:94 | caught: "saves the edited blocks..." and "keeps the stored blocks..." — the empty retest gained Required, saves blocked |
| E43 | `trainingCalendar.ts:102` `tokens.length === 0` → `!== 0` (D run) | fix: trainingCalendar.ts:102 | caught: "saves the edited blocks..." 486ms and "keeps the stored blocks..." — PUT body `waveWeeks: []` instead of null |
| E44 | `trainingCalendar.ts:107` `unknown.length > 0` → `> 99` (present in the SPA1 and E' runs) | fix: trainingCalendar.ts:107 | escaped: no test types any non-empty wave — `grep -rn "Enter build" src/Autonomics/ClientApp/src --include=*.test.tsx --include=*.test.ts` returns nothing; the unknown-token branch is unreachable from tests and no run containing the mutation showed a wave-related red |
| E45 | `trainingCalendar.ts:120` `if (match === null)` → `!== null` (X run) | fix: trainingCalendar.ts:120 | caught: "lists errors for unknown keys in an alert" red (a non-matching key fell through to `match[1]` and crashed) and "shows a calendar 400..." (a valid key returned null early, description absent) |
| E46 | `trainingCalendar.ts:126` `field === undefined \|\| index >= blockCount` → `field !== undefined \|\| ...` (F run) | fix: trainingCalendar.ts:126 | caught: "shows a calendar 400 on the block input it names" 169ms — a known field mapped to null, Start (1) description absent |
| E47 | `SummaryCardsView.tsx:75` `calendar.retestDate !== null` → `=== null` (SPA1 run) | fix: SummaryCardsView.tsx:75 | caught: "reads the re-test countdown as today..." — the Re-test row hidden on the non-null fixtures |
| E48 | `SummaryCardsView.tsx:78` `daysUntilRetest === 0` → `=== 1` (F run) | fix: SummaryCardsView.tsx:78 | caught: "reads the re-test countdown as today..." — " · 0 days left" instead of " · today" |
| E49 | `SummaryCardsView.tsx:99` `(summary.trainingCalendar !== null ? 1 : 0)` → `? 0 : 1` (F run) | fix: SummaryCardsView.tsx:99 | caught: "sizes the Training grid to its cards..." — base grid 5 → `xl:grid-cols-5` instead of `xl:grid-cols-4` |
| E50 | `SummaryCardsView.tsx:113` grid chain first two results swapped (`=== 5 ? cols-4 : === 4 ? cols-5 : cols-3`, X run) | fix: SummaryCardsView.tsx:113 | caught: "sizes the Training grid..." and "shows the training block card only when..." grid assertion red |
| E51 | `SummaryCardsView.tsx:114` `summary.trainingCalendar !== null` → `=== null` (E' run) | fix: SummaryCardsView.tsx:114 | caught: all 11 summary tests rendering the null-calendar fixture — `TrainingBlockCard(null)` crashed on `blockName` |
| E52 | `ThrottleCardView.tsx:159` `day.trainingCalendar !== null` → `=== null` (E run) | fix: ThrottleCardView.tsx:159 | caught: every ThrottleCardView test — the badge span rendered on null days and crashed on `weekNumber` |

### Findings
1. `TrainingCalendar.cs:25` — the null-settings guard is unproven: the empty-DTO mutation survived both analytics
   suites (E22), because no test passes a null calendar to `Resolve` or asserts the null result. The brief's resolver
   clause ("or `null` ... for no context") is the wire behaviour a null `settings.TrainingCalendar` produces.
   `dotnet test src/Autonomics.Analytics.Tests --filter-class '*RollupsTests*'` stays 50/50 with the mutation.
   Smallest fix: add `summary.TrainingCalendar.ShouldBeNull()` to an existing RollupsTests summary test that omits the
   calendar argument (the pre-task ones do).
2. `trainingCalendar.ts:107` — the unknown wave-token client error is unproven: no test types any non-empty wave
   (E44), so `> 0` vs `> 99` is invisible to the suite although the server rejects unknown tokens
   (`SettingsValidator.cs:246`, pinned in round 1 E4). Smallest fix: in `SettingsPage.test.tsx`'s "training calendar"
   describe, type "fly" into Wave weeks (1), Save, and assert /Enter build, deload, push or test/ under Wave weeks (1)
   with no PUT.

### Outside the change
none

### Done-when
- Decisions D1–D2 answered and followed — met: round 1; nothing visual or contractual changed since
- Settings storage & validation — met: round 1 E2/E4 plus this round's E10/E12-E15/E18-E20/E23, which pin every
  calendar validator branch including the three d0a37f7e tests' targets
- Calendar resolver — met: round 1 E3/E7; the null-settings guard itself is the E22 finding (CODE NO-GO, tests)
- Summary integration — met: round 1 plus E21/E47-E51
- Throttle integration — met: round 1 E1 plus E10/E16/E17/E52
- SPA & wire contract — met: round 1 plus E24-E46 for the 27 SPA branch lines; the unknown-wave branch is the E44
  finding
- Red-first tests — met: round 1 claim record and E1-E4; the d0a37f7e tests bite (E18-E20, 3 red/66 with only them red)
- Falsifier experiment — met: round 1 E1/E2, round 2 E8, this round E10-E52
- Amendment 1 (seeder) — met: round 1
- Amendment 2 (wave/retest semantics) — met: round 1 plus E13/E42/E43/E44 (the client wave parse is pinned except E44)
- Visual — met: round 1's 28 `right:` rows; no PNG changed since (d3ae2c2a..d0a37f7e is the test file only)
- `make check` then `make check-task` green — pending: check-task and the report run after the two findings are fixed
  and re-checked

### Observations
none

### Not reviewed
- The full ClientApp suite beyond the four touched test files, `make visual` (claim 86) and red-first at BASE remain
  claim-sourced, as in rounds 1-2
- Cycle attribution: mutations that share one test's first assertion were split across runs (round 3's table notes the
  run per row); a few early batched reds (SPA1) were re-proven clean later in the round rather than cited masked

## Round 4 — 0cc55d02 (re-check of round 3)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-ran round 3's two escaped mutations at 0cc55d02 in my worktree; I expected each to still survive
until the new pins bite. The empty-DTO mutation now reddens
`SummaryShouldAverageNonNullValuesCountInclusivelyAndIgnoreRowsOutsideTheRange` at its new `ShouldBeNull()` line
(1 red/49 green; clean 50/50) and `> 99` reddens the new unknown-wave-token test at its description assertion
(1 red/76 green; clean 77/77). The diff since d0a37f7e is 12 test-only lines, no production line.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E53 | `TrainingCalendar.cs:27` `return null;` → an empty `TrainingCalendarDayDto`, ran `dotnet test src/Autonomics.Analytics.Tests --filter-class '*RollupsTests*'` (1 red/49), restored and re-ran (50/50) | fix: TrainingCalendar.cs:25 | caught: `SummaryShouldAverageNonNullValuesCountInclusivelyAndIgnoreRowsOutsideTheRange` red at RollupsTests.cs:522 — the new `summary.TrainingCalendar.ShouldBeNull()` sees the empty DTO; round 3's E22 escape is closed |
| E54 | `trainingCalendar.ts:107` `unknown.length > 0` → `> 99`, ran `npx vitest run src/settings/SettingsPage.test.tsx` (1 red/76), restored and re-ran (77/77) | fix: trainingCalendar.ts:107 | caught: "refuses an unknown wave token with a client-side error and no PUT" red at SettingsPage.test.tsx:1349 — "fly" slips the guard and no error description renders; round 3's E44 escape is closed |

### Findings
none

### Outside the change
none

### Done-when
- Decisions D1–D2 answered and followed — met: round 1; nothing visual or contractual changed since
- Settings storage & validation — met: rounds 1 and 3 (E2/E4 and E10-E15, E18-E20, E23 pin every validator branch)
- Calendar resolver — met: round 1 E3/E7 plus E53: the null-settings branch now fails its owning test when neutered
- Summary integration — met: round 1 plus E21 and E47-E51
- Throttle integration — met: round 1 E1 plus E10, E16, E17 and E52
- SPA & wire contract — met: round 1 plus E24-E46 and E54: the unknown-wave branch fails its test when neutered
- Red-first tests — met: round 1 claim record and E1-E4; both new pins bite (E53, E54)
- Falsifier experiment — met: round 1 E1/E2, round 2 E8, round 3 E10-E52, this round E53/E54
- Amendment 1 (seeder) — met: round 1
- Amendment 2 (wave/retest semantics) — met: round 1 plus E13/E42/E43 and E54; the client wave parse is fully pinned
- Visual — met: round 1's 28 `right:` rows; no PNG changed since (0cc55d02's diff is the two test files only)
- `make check` then `make check-task` green — pending: check-task and the report run after this round

### Observations
none

### Not reviewed
- The full ClientApp suite beyond the touched test files, `make visual` (claim 86) and red-first at BASE remain
  claim-sourced, as in rounds 1-3