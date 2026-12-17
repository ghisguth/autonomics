# M4.56 — falsifier

## Round 1 — 785b2ed4 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I mutated every added branch of the diff in my scratch worktree (26 probes) and ran the owning test
class each time; I expected every one to go red. 22 went red on the named tests; four display-level branches survived
their mutation: the three planned-Z2 input-validation branches in `form.ts` and the no-summary Z2-flag dash cell in
`MarkdownReport.cs`, so those proof gaps are the finding.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `RunComparisons.cs:78` `Math.Max(3, eligible.Count / 3)` -> `eligible.Count / 3`, ran RunComparisonsTests | fix: RunComparisons.cs:78 | caught: 6 red (window theory 6/8/11 and the summary tests), run in isolation |
| E2 | `SettingsValidator.cs` Z2MaxAvgHrBpm bounds check and its two consts removed, ran SettingsValidatorTests | fix: SettingsValidator.cs:61-64 | caught: class Failed (the 79 and 221 cases) |
| E3 | `MarkdownReport.cs:332` flag cell `Text(s.Z2ComplianceFlag)` -> `Dash`, ran MarkdownReportTests | fix: MarkdownReport.cs:330 | caught: 1 red (RenderShouldShowAPlannedZ2FlagColumnOnlyWhenAPlannedZ2RunWasFlagged) |
| E4 | `RunComparisons.cs:70-72` eligible filter `? [.. runs.Where(..flag is null)]` -> `? runs`, ran RunComparisonsTests | fix: RunComparisons.cs:70-72 | caught: CalculateShouldExcludeFlaggedRunsFromTheLongZ2DeltasAndVerdict red |
| E5 | `RunComparisons.cs:16` MinimumSessions 6 -> 2 (same combined run as E4) | fix: RunComparisons.cs:73 | caught: CalculateShouldAnswerInsufficientDataWithoutDeltasBelowSixSessions (2 and 5) red |
| E6 | `RunsController.cs:55` stored ceilings replaced by 999/999, ran RunComparisonsComponentTests | fix: RunsController.cs:55 | caught: class Failed on GetComparisonsShouldGradePlannedZ2WithTheStoredCeilingsAndExcludeFlaggedRunsAsync |
| E7 | `ExportService.cs:80` stored ceilings replaced by 999/999, ran ExportComponentTests | fix: ExportService.cs:80 | caught: 1/13 red, exactly ExportShouldGradePlannedZ2WithTheStoredCeilingsAsync |
| E8 | `RunGroupView.tsx` z2Flag span removed, ran RunGroupView.test.tsx | fix: RunGroupView.tsx:173-178 | caught: "shows a planned-Z2 compliance flag prominently under the session date" red |
| E9 | `RunGroupView.tsx:231` `< 6` copy back to `=== 1` "One session" | fix: RunGroupView.tsx:231-233 | caught: "says there is nothing to compare below six sessions" red |
| E10 | `RunGroupView.tsx:235` noSummary `flagged > 0` -> `false` | fix: RunGroupView.tsx:235-238 | caught: "explains a long-run group short of six compliant sessions" red |
| E11 | `RunGroupView.tsx:331` exclusion note `flagged > 0` -> `false` | fix: RunGroupView.tsx:331 | caught: "notes the excluded runs when a group has flagged ones" red |
| E12 | `SettingsPage.tsx` `["runs"]` invalidation removed, ran SettingsPage.test.tsx | fix: SettingsPage.tsx:45-46 | caught: exactly 1/60 red (the Z2 save test), 59 green |
| E13 | `SettingsFormView.tsx` "Planned Z2" card removed, ran SettingsFormView.test.tsx | fix: SettingsFormView.tsx:135-142 | caught: 1/12 red (the two ceiling fields test), 11 green |
| E14 | `RunComparisons.cs:30` `settings ?? new RunClassificationSettings()` -> defaults 0/0 | fix: RunComparisons.cs:30 | caught: 7 red in the combined E14+E15 run (default-graded flag tests see "over 0" and extra flags) |
| E15 | `RunComparisons.cs:103` type guard widened to `LongZ2 or Threshold` | fix: RunComparisons.cs:103 | caught: CalculateShouldNotFlagOtherWorkoutTypes red in the same run |
| E16 | `SettingsValidator.cs:67` Z4 bound `is not (>= 0 and <= 120)` -> `> 120` only | fix: SettingsValidator.cs:67 | caught: 2/34 red (the NaN and -0.5 cases) |
| E17 | `MarkdownReport.cs` `header.Add("Z2 flag")` branch removed | fix: MarkdownReport.cs:375-379 | caught: 1/22 red (the header assertion) |
| E18 | `form.ts` z2 loop whole-number check removed, ran the two settings test files | fix: form.ts:112-114 | escaped: 72/72 green with the mutation; no test types a fractional z2MaxAvgHrBpm |
| E19 | `RunComparisons.cs` zero-limit arm of the Z4 ternary removed, ran RunComparisonsTests | fix: RunComparisons.cs:132-133 | caught: CalculateShouldReadAZeroZ4LimitAsNoZ4 red; the surviving arm's exact string is asserted by CalculateShouldFormatAFractionalZ4LimitInvariantly and CalculateShouldFlagAPlannedZ2RunOverTheZ4Limit |
| E20 | `RunComparisons.cs:136` `parts.Count == 0 ? null :` -> always the joined text | fix: RunComparisons.cs:136 | caught: the same run reddened every compliant-run null-flag assertion (E14+E15+E19+E20 together 7 red) |
| E21 | `RunGroupView.tsx:333` `{flagged === 1 ? "is" : "are"}` -> always "are", ran RunGroupView.test.tsx | fix: RunGroupView.tsx:333 | caught: 1/62 red (the one-run exclusion note expects "is") |
| E22 | `MarkdownReport.cs` no-summary Z2-flag dash cell branch removed, ran MarkdownReportTests | fix: MarkdownReport.cs:361-363 | escaped: 22/22 green with the branch gone; no test asserts column alignment of a flagged group's no-summary row |
| E23 | `form.ts` z2 loop empty-input "Required" branch removed | fix: form.ts:108-109 | escaped: 72/72 green; an empty z2 input would send 0 instead of an error |
| E24 | `form.ts` z2 loop non-finite "Enter a number" branch removed | fix: form.ts:110-111 | escaped: 72/72 green; "abc" would send NaN instead of an error |
| E25 | `RunComparisons.cs:90` `Summarise(..., eligible.Count)` -> `sessions.Count` | fix: RunComparisons.cs:90 | caught: 1/9 red in RunComparisonsComponentTests (the "first 3 vs last 3 of 7" summary pins the eligible count) |
| E26 | `MarkdownReport.cs:371-373` header `if (lockColumn) { header.Add("Cad lock min"); }` removed, ran MarkdownReportTests | fix: MarkdownReport.cs:371-373 | caught: 1/22 red (the cadence-column test pins the header cell) |
| E27 | read: `RunComparisons.cs:123` `r.AvgHrBpm is { } hr` null guard | fix: RunComparisons.cs:123 | equivalent: with the validated bound (>= 80) a null coerced to 0 can never exceed the ceiling, and CalculateShouldNeverFlagAMissingHeartRateOrZ4AsViolated pins the resulting null flag |
| E28 | read: `RunComparisons.cs:128` `r.Z4S is { } z4` null guard | fix: RunComparisons.cs:128 | equivalent: with the validated bound (>= 0) a null coerced to 0 can never exceed the limit (0 > 0 is false), same test pins the null flag |
| E29 | read: `RunComparisons.cs:70-71` `sessions.Any(flag)` and `type == LongZ2` guards of the eligible ternary | fix: RunComparisons.cs:70-71 | equivalent: filtering when no session carries a flag is the identity, and flags exist only on LongZ2 sessions (CalculateShouldNotFlagOtherWorkoutTypes and the green treadmill tests pin that) |
| E30 | read: `RunsController.cs:54-55` `_settings is null` side | fix: RunsController.cs:54-55 | equivalent: reachable only in compositions without ISettingsStore, where no stored ceiling exists and default grading is the only possible behaviour (asserted by the 3-arg Calculate flag tests) |

### Findings
1. The three planned-Z2 input-validation branches added in `form.ts` (empty -> "Required" at 108, non-finite ->
"Enter a number" at 110-111, fractional ceiling -> "Enter a whole number" at 112-114) have no test: each removed in
turn left SettingsPage + SettingsFormView 72/72 green, and the claim's "covered end-to-end by the
SettingsPage/FormView tests" only covers values and the PUT body, not a rejected input (the cadence-lock equivalent is
pinned by "refuses an empty or fractional cadence-lock threshold and sends nothing", the z2 mirror is not) — smallest
fix: extend the existing Z2 save test (or the cadence refusal test) with an empty and a fractional `z2MaxAvgHrBpm`
entry asserting the client errors and that no PUT is sent.
2. The no-summary Z2-flag dash cell in `MarkdownReport.cs` (361) has no test: removing it left MarkdownReportTests
22/22 green, so a flagged group without deltas renders a row one cell short of its header in the Markdown export —
smallest fix: assert the flagged group's no-summary row cell count (or its rendered dash column) in
MarkdownReportTests.

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/runs-desktop-light.png | Long run Z2 group: caution-colour flag line with warning icon under the Oct 17 date ("planned Z2, avg HR over 130", that row Avg HR 140), caution note "2 planned-Z2 runs over the Z2 ceilings are flagged below and left out of the deltas and verdict.", deltas present at window 3 over the 11 compliant of 13 | right: flag sits under the session date in the first cell, note above the table, no solid brand fill, columns aligned |
| pages.spec.ts/runs-desktop-dark.png | Same group and note in the dark palette | right: flag and note keep caution contrast on the dark surface, table legible |
| pages.spec.ts/runs-mobile-light.png | Stacked group cards with the same flag line and note | right: caution text present, single-column table scrolls, nothing overlapped |
| pages.spec.ts/runs-mobile-dark.png | Same on dark | right: same elements, contrast holds |
| pages.spec.ts/settings-desktop-light.png | "Planned Z2" fieldset between Cadence lock and Run classification: two labelled inputs (130, 5) with help lines quoting 80 to 220 and 0 to 120 | right: label above each field, help below, values match the defaults |
| pages.spec.ts/settings-desktop-dark.png | Same card on dark | right: inputs and help text legible, card border consistent with neighbours |
| pages.spec.ts/settings-mobile-light.png | Single-column form with the same two fields | right: fields full-width, labels adjacent |
| pages.spec.ts/settings-mobile-dark.png | Same on dark | right: as above |
| interactions.spec.ts/activity-run-desktop-light.png | Runs page with the activity drawer open over the first run of the changed page | right: drawer overlays without covering the flag group's header, page behind dimmed not blank |
| interactions.spec.ts/activity-run-mobile-light.png | Same on mobile | right: drawer stacks above the table, close control visible |

### Outside the change
none

### Done-when
- M4.56 settings & validation — met: SettingsValidatorTests 34 green at 785b2ed4 (my run) and red under E2/E16;
fields wired (SettingsFormView.test 12 green, E13 red); SettingsComponentTests 112/112 green including the
Z2-only-save reproject pin.
- M4.56 grading & exclusion — met: RunComparisonsTests 114 green (my run), red under E1/E4/E5/E14/E15/E19/E20;
RunsController and ExportService pass stored settings (component + export tests green, red under E6/E7/E25).
- M4.56 Runs UI & Markdown — met: RunGroupView.test 62 green (my run), red under E8-E11/E21; MarkdownReportTests 22
green, red under E3/E17/E26 (E22 escaped, finding 2); ExportMarkdown.md golden in diff.
- M4.57 six-session rule — met: insufficient-data and window tests green, red under E1/E5; noSummary copy green, red
under E9/E10.
- Wire contract & goldens — met: wireContract.test.ts green in my runs; ApiGoldenSnapshotTests green (my run) with
api-settings.json, api-runs-comparisons.json, ExportMarkdown.md updated in the diff; api-weekly.json untouched and
green (WeeklyRollups only reads Sessions, so the 6-session rule cannot move it).
- Red-first tests — met: at BASE `RunComparisons.Calculate` takes three arguments and the old window InlineData
(2,1)(5,1)(6,2)(8,2) is what E1-style mutations restore; the new tests fail on those shapes.
- Falsifier experiment — met: this round, 26 probes in the scratch worktree only.
- Visual — met: the ten changed shots judged above; `make visual` 86 passed is the implementer's claim, my pixel
judgement is the table above.
- make check / make check-task — pending: check-task runs after the fixes below; make check not rerun by me (my
per-class runs cover every changed test: 114/34/22/13/112/20/36 and SPA 134 green at 785b2ed4).

### Observations
- The deltas caption on the Runs page ("first 3 vs last 3 of 13") counts all sessions including the two flagged,
while the server's verdictSummary and the exclusion note use the eligible count ("of 11"); the caption composition
(`Changes sessionCount={group.sessions.length}`) predates this task, so this is wording only, not a behaviour change.
- `visual/fixtures/runs.ts` keeps its static `WINDOW = 3` while the server uses `max(3, N/3)`; a pre-existing
mock-data divergence the diff preserved (the fixture's exclusion mirror is correct).
- `src/runs/testFixtures.ts` and `throttle/ThrottleCard.test.tsx` are outside the brief's Touch list; the new required
DTO fields make those updates unavoidable for compilation.

### Not reviewed
- Full ClientApp suite (1254) and `make check` were not rerun by me; only the changed test files and classes above.

## Round 2 — d07a420f (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the four probes that escaped round 1 (E18/E22/E23/E24) against d07a420f in the scratch
worktree, expecting each to now turn exactly the new test red. Each did: one red per mutation with the rest of the
owning file green (60/61 SPA, 22/23 Markdown), and both new tests green at HEAD before the mutations (61/61,
23/23). The diff since 785b2ed4 touches only the two test files (+55 lines, no production line), so round 1's
branch coverage carries over unchanged.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Re-ran E23: z2 loop's empty-input "Required" branch removed (`form.ts`), ran SettingsPage.test.tsx | fix: form.ts:108-109 | caught: exactly 1 red — "refuses an empty or fractional planned-Z2 ceiling and sends nothing" fails on findByText("Required") (an empty input would send 0); 60 green |
| E2 | Re-ran E18: z2 loop's `field.kind === "int" && !Number.isInteger(number)` -> `false`, ran SettingsPage.test.tsx | fix: form.ts:112-114 | caught: 1 red — the new test fails on "Enter a whole number" (12.5 would send with no error); 60 green |
| E3 | Re-ran E24: z2 loop's `!Number.isFinite(number)` branch removed, ran SettingsPage.test.tsx | fix: form.ts:110-111 | caught: 1 red — the new test's direct toRequest assertion fails `expected false to be 'Enter a number'` ("1e999" -> Infinity reaches the body since z2MaxZ4Min is decimal); 60 green |
| E4 | Re-ran E22: delta row's `if (flagColumn) { cells.Add(Dash); }` removed (`MarkdownReport.cs`), ran MarkdownReportTests | fix: MarkdownReport.cs:361-363 | caught: 1 red — RenderShouldKeepTheDeltaRowAlignedWhenTheZ2FlagColumnAppears fails on deltaRow.Length (row one cell short of the header); 22 green |

### Findings
none

### Outside the change
none

### Done-when
- M4.56 settings & validation — met: round 1 (SettingsValidatorTests 34 green, red under E2/E16; fields wired, E13);
no production change since 785b2ed4, so carried over.
- M4.56 grading & exclusion — met: round 1 (RunComparisonsTests 114 green, red under E1/E4/E5/E14/E15/E19/E20/E25;
stored ceilings wired, red under E6/E7); carried over.
- M4.56 Runs UI & Markdown — met: round 2 E4 (MarkdownReportTests 23/23 green at d07a420f; E22 re-run red on the new
test, closing round 1 finding 2); RunGroupView 62 green in round 1 (red under E8-E11/E21); goldens unchanged since.
- M4.57 six-session rule — met: round 1 (window and insufficient-data tests green, red under E1/E5; noSummary copy
green, red under E9/E10); carried over.
- Wire contract & goldens — met: round 1 (wireContract.test.ts and ApiGoldenSnapshotTests green, goldens updated in
the diff); carried over.
- Red-first tests — met: round 1 (BASE shapes restore the old behaviour); round 2 adds: the four probes were green at
785b2ed4 without the new tests and are red at d07a420f only through them, so the new tests are the missing red.
- Falsifier experiment — met: round 1 26 probes plus round 2's 4 re-runs, all in the scratch worktree only.
- Visual — met: round 1's baseline table (ten shots judged); no shot changed since (diff is tests only).
- make check / make check-task — pending: check-task runs after this GO round; make check not rerun by me.

### Observations
none

### Not reviewed
- Full ClientApp suite (1254), the full dotnet suite and `make check` were not rerun in round 2; only the two changed
test files and MarkdownReportTests at d07a420f.
