# M4.38 — falsifier

## Round 1 — bf8194eb (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I tried to break the claim by undoing five rule/threshold/text hunks the implementer's 19-item list did
not cover, in the scratch worktree `/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.38`. I expected each undo to
turn a new test red; all five did: (1) weight kg/week rate made signed ->
`WeightShouldPrintABelowChangeAndANegativeFatFreeChange`
red; (2) the fat-free format's third (zero) section removed -> `WeightShouldPrintAFatFreeChangeOfZeroWithoutASign` red;
(3) `Efficiency` fed the whole-second-rounded pace instead of the unrounded median ->
`LongRunShouldRoundThePaceOnceToWholeSeconds` red (6 % became 7 %); (4) the load clause's `unchanged` branch removed ->
`HrvTextShouldCarryTheLoadClauseAndSuppressTheLoadTopic` red; (5) the hrv zero-baseline skip removed ->
`HrvShouldSkipWhenTheBaselineMeanIsZero` red. These pin the amendment's decisions (unsigned rate, 0.00 without a sign,
E from UNROUNDED medians, hrv skipped when the baseline is not above 0). I also re-ran all four Done-when suites at
HEAD:
Analytics.Tests 481/0, Autonomics.Tests 223/0 (WireContractTests green), ComponentTests 564/0, SPA vitest 1019/0 — all
match the claim. `GetSummaryAsync` is untouched and uses only `_store` (amendment honoured); the no-DB 503 test passes
with both stores removed from DI.
### Findings
none
### Done-when
- `WeeklyDigest.cs` static `Calculate` over weeks + long-Z2 sessions; `WeeklyRollups.Calculate` gains required `runs`;
  controller and export pass runs — met: diff verified; the required parameter is compile-enforced (every call site
  updated, build green; 19 call sites in `RollupsTests.cs` alone).
- DTOs: `WeeklyResponse.DigestWeekStart`/`Digest`, `DigestObservationDto` (required Topic/Text/Value/Baseline),
  `DigestTopic` with `[JsonStringEnumMemberName]` — met: verified.
- `WeeklyDigestTests.cs` fails at Base, every listed synthetic case — met: 36 new tests covering each brief boundary
  (exact-text tests exist per topic; see the Observations note on their punctuation).
- `RollupsTests.cs` DigestWeekStart+Digest test, long-Z2-reaches-digest test, existing calls gain `[]` — met: both new
  tests present and green.
- `WeeklyComponentTests.cs` long-Z2 from `GET /api/weekly` — met:
  `GetWeeklyShouldReadTheRangeRunsSoALongZ2RunReachesTheDigestAsync` asserts value 1.048 / baseline 0.989; a controller
  passing no runs would fail it (the golden dataset has only an `other` run).
- Wire contract both sides — met: WireContractTests green (223); `types.ts` + `wireContract.json` +
  `wireContract.test.ts` (logical diff is exactly the digest additions; `--ignore-all-space` confirms the rest is
  prettier re-indentation) + visual fixture `buildWeekly`.
- Golden `api-weekly.json` gains the two keys; `ExportMarkdown.md` byte-identical — met: the golden now answers
  `digestWeekStart: "2026-11-30"` and `digest: []`; `git diff b867dfc..HEAD --stat` for `ExportMarkdown.md` and
  `visual/baselines/` is empty; no PNG in the whole diff.
- ANALYTICS.md §7 states every rule/threshold + calibration; API.md names the two keys — met: all thresholds, gates,
  calibration line, partial-last-day and mean-of-means notes present; API.md weekly bullet names `digestWeekStart` and
  `digest`.
- No SPA rendering, no baseline PNG change — met: no PNG added/changed/deleted.
- `make check` then `make check-task` green — implementer claims `make check` GREEN; I re-ran the four test-suite
  constituents green myself (check-task is out of my scope).
### Observations
- Observation-text punctuation is inconsistent (wording nit, not a behaviour defect — the topic selection, thresholds,
  numbers and order are all correct). The brief's five example sentences each end with a period inside the closing
  quote (rule 1: `sed -n '45p' docs/features/briefs/M4.38.md` shows `...(588.6 vs 219.6)." The load clause ...`, the
  quote closing after the period; American convention would also put a quoted complete sentence's period inside, so the
  brief alone does not settle ownership). The implementation ends only the load sentence with a period
  (`WeeklyDigest.cs:164`); the hrv (`:109`), restingHr (`:142`), longRun (`:204`) and weight (`:243`) templates omit it.
  So one sentence ends with a period and four do not. Recommendation: make all five consistent — append `.` to the hrv,
  restingHr, longRun and weight templates and re-pin the four exact-text expectations in `WeeklyDigestTests.cs` (or drop
  load's period and update `LoadShouldFireAtTheRatioBoundaries`) — ideally before the Markdown-export and SPA follow-up
  tasks bake the strings into `ExportMarkdown.md` and visual baselines. Not a NO-GO: it is punctuation, the analytical
  behaviour is right, and the skill classes wording nits as informational.
- `ExportComponentTests.cs` is touched but is not on the brief's Touch line; the implementer disclosed this. The brief
  names it under "Existing tests on this path" (the export-weekly-equals-route rule) and the commit plan says "component
  test", and without the added test the `ExportService` runs hunk would be unnoticed by any test (the brief's own step
  6.2). Acceptable; not a scope violation.
- The load topic's `Value` is the unrounded `TotalLoad` while `Baseline` is rounded to 1 decimal; the brief specifies
  rounding only for longRun (3 decimals) and weight (the means), so this is defensible, not a defect.
- hrv/restingHr print `baseline.Count` (the B window, 2 to 4) even when some B weeks carry no value, while the mean
  skips blanks; the brief's "say the real B count (2 to 4)" matches this and
  `DigestShouldNeverTakeALeadingClippedWeekIntoTheBaseline` pins it deliberately.
### Not reviewed
- `make check` / `make check-task` as a whole and `make visual` screenshots (no PNG changed; the visual fixture only
  gains the two digest keys). The remaining ~15 of the implementer's hunk-undo experiments (threshold ratios, gates)
  were not individually re-run; the full suites are green and the five experiments above plus their list cover the
  amendment's decisions.