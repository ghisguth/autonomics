# M6.72 — falsifier

## Round 1 — b93516a (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK (M6.72):** GO
**TASK (M6.73):** NO-GO — Done-when item 1: the Below-branch ETA (`BodyGoal.cs:85`) is unpinned; E5 escaped.
**Experiment:** I dropped the M6.72 guard in the scratch worktree and ran the DayTags suite — the `[9]` case went red
with 500; I fed the rounded distance to `ProjectEta` and ran BodyGoal — the unrounded-ETA test went red (3/8 vs
3/7); at base a0d94e0f with the HEAD test files, exactly the red-first and `[9]` cases failed while both
`passes-at-base:` pins passed; probing the other paths into each class: a first-element-only guard went red on a
mixed list and the empty-list replace test (the shipped `.Any` guard passes both), and rounding only the Below
branch stayed green in all 26 BodyGoal tests — the one escaped path.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Guard dropped in the worktree; ran `'*DayTags*'` | fix: DayTagsController.cs:84 | caught: `[9]` red — 500 not 400; 1/11 |
| E2 | Fed the rounded distance to ProjectEta; ran BodyGoal | fix: BodyGoal.cs:84,88 | caught: unrounded-ETA red 3/8 vs 3/7 |
| E3 | Base a0d94e0f with HEAD test files; ran both suites | Done-when M6.73:2 | caught: only red-first and `[9]` red; pins green |
| E4 | Mixed `["illness",9]` case added; guard neutered to Tags[0] | bug class: M6.72 | caught: mixed + empty-list red; `.Any` covers both |
| E5 | Rounded only the Below branch; ran both BodyGoal suites | bug class: M6.73 | escaped: 26/26 green; Below rounding unpinned |
| E6 | Reported distance unrounded; ran BodyGoal | bug class: M6.73 | caught: red on the 6.93m assertion; 1/21 failed |
### Findings
1. M6.73: the Below-branch ETA (`src/Autonomics.Analytics/BodyGoal.cs:85`) is unpinned. Every existing Below test
   distance is exact to 2 decimals (E6: the pins' raw equals rounded), so rounding that branch's distance back keeps
   26/26 green under E5's mutation. Shown by E5, then:
   `dotnet test --project src/Autonomics.Analytics.Tests --filter-class '*BodyGoal*'` (21/21 green), and the
   ComponentTests run (5/5 green). Smallest fix: add a Below+rising case whose raw distance has more than 2
   decimals and straddles a ceil boundary (mirror the Above red-first case), or ask for an Amendment.
### Outside the change
none
### Done-when
M6.72:
- The controller rejects an undefined tag value with 400 in the API's error shape, guarded with `Enum.IsDefined` —
  met: the diff adds the guard in `PutAsync` (`errors["tags"]`, `ValidationProblemDetails`), mirroring
  `ReprocessController.cs:73`; E1 proves the guard is the live line; unknown names still 400 at binding (the existing
  `["flu"]` case green), so numbers and names both answer 400.
- `[9]` added to `PutDayTagsShouldRejectABadRequestAsync`; existing name cases stay green — met: 11/11 at HEAD; E3
  shows the `[9]` case red at base and the other 10 green.
- DayTags and `'*WireContract*'` green; `make check` green — met: DayTags 11/11; WireContract 3/3 run in
  `src/Autonomics.Tests` — the only project with `*WireContract*` tests (zero matches in ComponentTests; the brief's
  implied path is stale, disclosed); `make check` GREEN, exit 0.
- Falsifier experiment: drop the guard — `[9]` goes red (500 again) — met: E1, scratch worktree under /private/tmp.
- `make check-task` green — NOT YET RUN: the implementer runs it after this round (the falsifier is barred from it);
  the registry row is `in-progress`.
M6.73:
- The ETA computes from the unrounded band distance (`BodyGoal.cs:81,85`); the red-first test pins a differing ETA —
  NOT met on proof: the code is right on both calls (`bandDistance!.Value`), but the pin requirement is proven only
  for the Above path; the Below path at line 85 escapes every test (E5: rounding it back keeps 26/26 green).
- Tests for the below-and-rising ETA branch and the min-only band; pins, the report says which — met (tests): both
  added with `// passes-at-base:` markers; E3 proves both green at base. The report statement is pending —
  `docs/features/reports/M6.72.md` does not exist yet; the claim says it will say so.
- `API.md:388` says `bandPosition` and `leanStatus` are `unknown` without readings — met: the diff rewrites the
  sentence (`docs/architecture/API.md:389`).
- Both BodyGoal suites and `make check` green — met: `src/Autonomics.Analytics.Tests` 21/21 and ComponentTests 5/5
  (`src/Autonomics.Tests` holds zero BodyGoal tests — the brief's path is stale there too, disclosed); `make check`
  GREEN; no golden moved (the diff touches 5 files, none a golden; `visual-baselines ok`).
- Falsifier experiment: round before dividing — the unrounded-ETA case goes red — met: E2, scratch worktree.
- `make check-task` green — NOT YET RUN: same as M6.72, the implementer's step after this round.
### Observations
- Both briefs name stale test-project paths (M6.72 WireContract → `src/Autonomics.Tests`; M6.73 BodyGoalTests →
  `src/Autonomics.Analytics.Tests`; the controller → `src/Autonomics/Controllers/`); resolved mechanically,
  disclosed in the claim, verified by search — intent unambiguous.
- `make check`'s `tests-fail-at-base INFO 1` is the red-first test failing at base (E3: exactly one failure); the
  claim calls the INFO "the two waived pins" — wording only, the gate is GREEN.
### Not reviewed
`make check-task` and the report file — the implementer's steps after this round, barred to the falsifier.

## Round 2 — b844e33 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.72):** GO (carried forward from round 1; nothing in b93516a..b844e33 touches its surface — the only
code change is one test in `BodyGoalTests.cs`, the other commit is the registry `rejections` line)
**TASK (M6.73):** GO
**Experiment:** I re-applied round 1's E5 — rounded only the Below-branch distance (`Round(bandDistance)!.Value`
into `ProjectEta`) in a fresh scratch worktree at b844e33c — and ran `'*BodyGoal*'`; I expected the new Below pin
to go red a day later; it did: `EvaluateShouldProjectTheBelowEtaFromTheUnroundedDistanceKg` failed
`12/13/2026` expected `12/14/2026`, 1 failed / 21 succeeded, exactly the implementer's mutation run. Restored the
file; re-ran both BodyGoal suites (22/22, 5/5) and `make check` (GREEN, exit 0) at HEAD.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E7 | Re-applied E5 in `/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.72`: `ProjectEta(lastReadingDate, Round(bandDistance)!.Value, weightRate.Value)` on the Below branch only; ran `dotnet test --project src/Autonomics.Analytics.Tests --filter-class '*BodyGoal*'` | bug class: M6.73 (round-1 E5 escape) | caught: only the new test red — `BandEta should be 12/13/2026 but was 12/14/2026`; 1 failed / 21 succeeded; file restored, worktree clean |
### Findings
none
### Outside the change
none
### Done-when
M6.72 (carried forward from round 1, GO; commands not re-run per the assignment — the diff since b93516a touches
no M6.72 file):
- `Enum.IsDefined` guard, `[9]` test case, DayTags/WireContract/`make check` green, drop-guard experiment,
  `make check-task` — all as round 1; `make check-task` still the implementer's next step.
M6.73:
- ETA computes from the unrounded band distance; a red-first test pins a differing ETA — met: code right on both
  calls; round 1's escaped Below path is now pinned by `EvaluateShouldProjectTheBelowEtaFromTheUnroundedDistanceKg`
  (E7: rounding that branch reddens exactly it, 12/13 vs 12/14).
- Tests for the below-and-rising ETA branch and the min-only band; the report says which — met (tests): the
  below-and-rising pin added in b844e33 (min-only band test pre-existed); the report statement is still pending —
  `docs/features/reports/M6.72.md` does not exist yet; the report is written after this GO.
- `API.md:388` `unknown` wording — met in round 1; untouched since.
- Both BodyGoal suites and `make check` green — met: re-run at HEAD b844e33c — Analytics 22/22, ComponentTests
  5/5, `make check` GREEN exit 0; no golden moved (diff touches one test file; `visual-baselines ok`).
- Falsifier experiment: round before dividing — the unrounded-ETA case goes red — met: E2 (round 1, Above) and
  E7 (round 2, Below).
- `make check-task` green — NOT YET RUN: the implementer's step after this round.
### Observations
none
### Not reviewed
`make check-task` and the report file — the implementer's steps after this round, barred to the falsifier.
