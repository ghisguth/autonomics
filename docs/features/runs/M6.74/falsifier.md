# M6.74 — falsifier

## Round 1 — 29cb3d95 (first pass)
**CODE:** n/a (group of T0 docs + T1 refactor)
**Class:** tests
**TASK (M6.74):** GO
**TASK (M6.75):** NO-GO — Done-when 5: null branch kept, claimed tested, no test reaches it
**Experiment:** I emptied the null-branch body in SettingsValidator in the scratch worktree and ran the claimed reaching
test; I expected the null InlineData case to go red; it stayed 4/4 green. A probe dumping the response shows the 400 is
the model-binding error "The BaselineExcludedTags field is required.", raised before the validator runs. The mandated
ScanLags experiment (E1) went red as required.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | ScanLags window lags `k + 1` to `k`; ran H4 scan test | Done-when 7 | caught: red on LagWeeks 0 vs 1 |
| E2 | MapFit PearsonR 3 to 2; ran golden + controller | Done-when 3 | caught: controller 3/4 red; golden missed |
| E3 | Weeks min/max dropped the readings half; ran HypothesisWeeks | Done-when 1 | caught: 1/7 red |
| E4 | Emptied null-branch body; ran 4-case filter + probe | Done-when 5 | escaped: 4/4 green; 400 from binding |
| E5 | StoreNoGapAsync gap 0 to 28; ran Throttle suite | Done-when 4 | caught: 5/21 red |
| E6 | Grep callers/tests of null path | bug class: SettingsValidator.cs | escaped: single caller; binding refuses null |

### Findings
1. M6.75 Done-when item 5 is unmet: the branch at `SettingsValidator.cs:194` is kept and the report says "tested",
   but the only claimed reaching test does not reach it. Shown by (falsifier worktree, branch body emptied):
`dotnet test src/Autonomics.ComponentTests --filter-method '*PutSettingsShouldRejectABad*'`
   — 4/4 green under the mutation; the null case's 400 is the model-binding error "The BaselineExcludedTags field is
   required.", raised before the validator. No test sets `BaselineExcludedTags = null` or asserts `Must not be null.`
   Smallest fix: add one unit test to `SettingsValidatorTests` calling `SettingsValidator.Validate` with a null
   `BaselineExcludedTags` and assert `Must not be null.`, or drop the branch with the reason in the commit, as the
   brief's decision allows.

### Outside the change
`src/Autonomics.ComponentTests/Baselines/Api/api-hypotheses.json` carries null statistics for every field, so the golden
snapshot cannot see rounding or stat changes on this route (E2's mutation stayed 20/20); the pinning comes from
`HypothesesControllerTests` instead. Pre-existing, no verdict effect. Command: E2 in the falsifier worktree.

### Done-when
- M6.74 route row — met: `docs/architecture/API.md:140` matches the neighbouring rows' shape; `Definitions` has 14
  entries (`HypothesisEngine.cs:23-38`), so "the 14 POC tests" is accurate.
- M6.74 bias sentence — met: `docs/architecture/ANALYTICS.md:477-478` states it; `tools/check.py wrap` on both docs
  GREEN (re-run), changed lines within 120 columns.
- M6.74 day example — met: `ANALYTICS.md:361` reads "Red through day 46, Green from day 47".
- M6.74 T0 name-only — met: `git diff --name-only 8e226b8..440169f` lists exactly `docs/architecture/API.md` and
  `docs/architecture/ANALYTICS.md`.
- M6.75 ScanLags / Average / weeks — met: code matches the claim; `*Hypothesis*` 56/56 (re-run); E1 and E3 go red
  under mutation, so the tests pin the moved code.
- M6.75 SqrtPi private — met: `git grep -n SqrtPi -- src` shows only `HypothesisStatistics.cs:15` and internal uses
  at `:291` and `:321`.
- M6.75 one MapFit — met: one helper serves both mappers; rounding pinned by `*HypothesesControllerTests*` (E2: 3/4
  red under mutation); golden 20/20 clean re-run; wire contract `*WireContract*` 3/3 (in `Autonomics.Tests`, re-run).
- M6.75 one StoreThrottleAsync — met: the diff replaces both inline blocks and `StoreNoGapAsync` delegates; E5: 5/21
  red under mutation; `*Throttle*` 21/21 clean (re-run).
- M6.75 validator null branch — NOT met: see Findings 1 (E4 escaped).
- M6.75 test commands — met by equivalents: `*Hypothesis*` 56/56, `*HypothesesControllerTests*` 4/4, `*Throttle*`
  21/21, `*ApiGoldenSnapshot*` 20/20, `*Hypotheses*` 2/2, validator method filter 4/4, `*WireContract*` 3/3 (all
  re-run in the falsifier worktree at HEAD). The literal
  `dotnet test --project src/Autonomics.Tests --filter-class '*Hypothesis*'` exits 8 "No tests ran" — it matches zero
  classes; the claim says so and ran the equivalents.
- M6.75 falsifier experiment — met: E1 red, exactly as the Done-when requires.
- M6.75 `make check-task` — not run by me (the implementer runs it after the falsifier, per contract); `make check`
  was claimed GREEN and is not re-run here.

### Observations
- The M6.75 Done-when command `--project src/Autonomics.Tests --filter-class '*Hypothesis*'` is defective in the
  brief: no class in that project contains the substring `Hypothesis` (the engine tests live in
  `Autonomics.Analytics.Tests`; the controller class is `HypothesesControllerTests`). The implementer disclosed this
  and ran the equivalents.
- The claim lists `*WireContract*` 3/3 among the ComponentTests filters; the class lives in `Autonomics.Tests`
  (3/3 there).
- The claim's phrasing "an explicit JSON null overrides the model default over HTTP" describes the probe's mechanism
  correctly but misattributes the resulting 400 to the validator branch; it is the model-binding error.

### Not reviewed
`make check` and `make check-task` (not re-run per the falsifier contract); no PNGs in the diff, so no image review.

## Round 2 — 06af510d (re-check of round 1)
**CODE:** n/a (T1)
**Class:** —
**TASK (M6.74):** GO
**TASK (M6.75):** GO
**Experiment:** I neutered the new single branch of `CheckExcludedTags` in the scratch worktree; I expected the `[9]`
rejection case to go red; it did (500 instead of 400). A direct-null probe confirmed the dropped branch's old
behaviour is gone: an explicit null now NREs, on a path no production caller takes.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `if (false && tags.Any(...))` in the worktree; ran the 4-case `PutSettingsShouldRejectABadBaselineExcludedTagsList` theory | fix: SettingsValidator.cs:194 | caught: 1/4 red, `[9]` case 500 vs 400; the unit suite stayed 19/19 (it has zero ExcludedTags coverage; the pin is the component suite) |
| E2 | Re-ran the same 4-case theory at HEAD, unmutated | Done-when 5 | caught: 4/4 green — the explicit `"null"` InlineData still 400s via model binding ("The BaselineExcludedTags field is required.") after the branch is dropped |
| E3 | Probe test: `SettingsValidator.Validate` called directly with `BaselineExcludedTags = null!` | bug class: SettingsValidator.cs null path | caught: NRE at `CheckExcludedTags` (:194) — the old "Must not be null." 400 no longer exists on the direct-call path; unreachable in production (sole caller `SettingsController.cs:67` sits behind binding, which refuses explicit null per E2, and the DTO default is `[]`), and the orchestrator's drop decision covers it |
| E4 | `grep -n "Must not be null" src/Autonomics/Controllers/SettingsValidator.cs`; grep tests for `BaselineExcludedTags = null` | Done-when 5 | caught: only `:208` (ValidateRule's runClassification, pre-existing at base `:210`); no test assigns null |

### Findings
none

### Outside the change
none new; round 1's note stands (`api-hypotheses.json` golden carries null statistics, so it cannot see stat changes
on that route).

### Done-when
- M6.75 validator null branch — met: the branch is dropped with the reason in the commit (comment at
  `SettingsValidator.cs:189-190` plus commit 06af510's message); the grep finds only the pre-existing ValidateRule
  hit; the null InlineData still 400s via binding (E2); `SettingsValidatorTests` 19/19 and `SettingsComponentTests`
  106/106 re-run green at 06af510d. The brief's literal grep path `src/Autonomics.Api/SettingsValidator.cs` does not
  exist (the file lives at `src/Autonomics/Controllers/SettingsValidator.cs`) — a stale brief path, same kind as
  round 1's `--filter-class` observation; the corrected path was used.
- All other M6.75 items — unchanged since round 1: `git diff 29cb3d9..HEAD --name-only` touches only
  `SettingsValidator.cs` and `registry.yaml`, so the analytics, MapFit, throttle and contract items (met at 29cb3d9)
  cannot have regressed; the component re-run covers the settings surface.
- M6.74 — GO stands from round 1; not re-litigated.

### Observations
- `SettingsValidatorTests` has zero `BaselineExcludedTags` coverage: under E1 the unit suite stayed green and only the
  component theory caught the neutered enum check. Pre-existing shape, not a regression of this change; the component
  pin is sufficient.
- The report that "says which" (dropped) is written at `make end-task`; the run dir holds only `falsifier.md` today.
  The commit carries the reason.

### Not reviewed
`make check` / `make check-task` (not re-run per the falsifier contract); no images in the diff.
