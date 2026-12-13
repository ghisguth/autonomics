# M6.18 — falsifier

## Round 1 — bd43460 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.18):** GO
**TASK (M6.9):** GO
**TASK (M6.8):** GO
**Experiment:** I neutered all six production fixes back to their Base form in a scratch worktree at the
reviewed HEAD `bd4346015273418a89fb3ea277e37914094dac99` (`RunComparisons.cs:91/105/138`,
`TrainingRollup.cs:22`, `StrengthProgression.cs:47`, `FitScalarExtractor.cs:36-39`, and M6.18's
`WeeklyRollupsView.tsx` `isEmpty`); I expected the new tests to go red exactly as the claim captures.
They did: `dotnet test` Analytics.Tests failed 8/432 (the six M6.8 tests, the M6.9 theory row
`(null, -2.0 → Mixed)`, and `CalculateShouldNotCallASlowerRunEasierWithoutAHeartRate`), Garmin.Tests
failed 1/255 (`SessionShouldLeaveWattsPerBeatNullWhenThePowerIsZero`), and
`npx vitest run src/summary/WeeklyRollupsView.test.tsx` failed 3/12 (the three body-only cases; the
all-null empty-state case stayed green) — matching the implementer's red evidence test-for-test. At the
same HEAD the projects are green (Analytics 432/432, Garmin 255/255) and the M6.18 file is 12/12,
exit 0. I also decompiled `Pace`, `Exact.Of` and `JudgeSteadyState` from the built DLL to confirm the
M6.9 verdict path (a null HR delta falls to `Mixed`) and that the M6.8 pace fallback flows through the
single `Pace` (no second formula). The guard
`CalculateShouldStillAnswerWorkMinutesPerWeekWhenOneMovingTimeIsZero` stayed green under neutering, as
the implementer disclosed (it passes at Base by construction).
### Findings
1. none
### Done-when
- M6.18 `isEmpty` counts body values (`WeeklyRollupsView.tsx:13-17`, `value !== null`,
  `Object.values`) — met: read at HEAD, tabs, matches the brief's exact code.
- M6.18 three new vitest cases fail on Base, pass at HEAD — met: neutered `isEmpty` to Base →
  3 failed | 9 passed (the three new cases); HEAD → 12 passed, exit 0.
- M6.18 `make test-client` green — met by claim (exit 0, 962 tests); I re-ran only the changed file
  (12/12); the full client sweep was not re-run (cap).
- M6.18 `make visual` green, no baseline changes — met: `git diff BASE..HEAD` shows no PNG/baseline
  change; the `weeklyEmpty` fixture is all-null body, so the empty state still renders (fixture not
  re-read, cap).
- M6.9 `RunComparisons.cs:138` exact line, nothing else in the file — met: line reads
  `if (pace > Step && avgHrBpm < Step && (avgHrBpm <= -1m || avgRespiration <= -1m))`; commit
  `77cc631` touches only this line in the file.
- M6.9 `FitScalarExtractor.cs:36-39` exact (`avgHr is > 0 && avgPower is > 0` + `avgPower.Value`) —
  met: read at HEAD, tabs, two levels.
- M6.9 `FitActivityScalars.cs:7` `Version = 2` — met: HEAD reads 2, Base read 1.
- M6.9 new theory `JudgeShouldNeedAHeartRateDeltaBelowTwoForEasierAtSlowerPace` after the dead-band
  test, five exact rows — met: placed at `RunComparisonsTests.cs:385` after
  `…DeadBandOnTheSteadyStatePace` (370); rows match; row `(null,-2.0)` fails at Base (neutered run).
- M6.9 fact `CalculateShouldNotCallASlowerRunEasierWithoutAHeartRate` — met: placed after the theory;
  asserts `Mixed`; fails at Base (neutered run → `EasierAtSlowerPace`).
- M6.9 fact `SessionShouldLeaveWattsPerBeatNullWhenThePowerIsZero` after the session test — met:
  `FitScalarExtractorTests.cs:279` after `…WattsPerBeat` (267); fails at Base (neutered Garmin run,
  1/255).
- M6.9 `ActivitiesComponentTests.cs:84` `FitVersion.ShouldBe(2)` — met: read at line 84.
- M6.9 docs `ANALYTICS.md:112` rule version 2, `:123-124` two-line session rule, `GARMIN.md:298`
  `Version = 2` — met: read at HEAD.
- M6.9 Analytics.Tests + Garmin.Tests green unpiped — met: re-ran both (432/432, 255/255).
- M6.8 `TrainingRollup.cs:22` counts moving time only when `> 0` — met: read at HEAD.
- M6.8 `RunComparisons.cs:91` same; `Pace` falls back to `DurationS * 1000 / DistanceM`, null unless
  both `> 0`, flows through the one `Pace` — met: read + decompiled (`Exact.Of` uses
  `Delta(first, last, Pace)`).
- M6.8 `StrengthProgression.cs:47` keeps only `MovingS > 0` — met: `.Where(m => m is > 0m)` read at
  HEAD.
- M6.8 new tests each failing at Base — met: the neutered run fails all six (Rollups 1,
  RunComparisons 4, Strength all-zero 1); the 0-next-to-3000 guard stays green as disclosed.
- M6.8 existing tests stay green (`RollupsTests.cs:305`, `RunComparisonsTests.cs:194-204`) — met:
  full suite 432/432; the pinned tests are context-only in the diff (unchanged content).
- M6.8 docs `API.md` runTimeS/durationS/pace/workMinutes + `ANALYTICS.md:200-201` — met: read at HEAD
  (the brief's BASE line numbers shifted; content correct).
- M6.18/M6.9/M6.8 `make check` then `make check-task` green — `check-task` is forbidden to the
  falsifier; `make check` met by claim (exit 0, no new suppressions); not re-run (cap).
### Observations
- The M6.8 pace fallback uses elapsed `DurationS` (not the moving-or-elapsed value shown on the
  session) — this is per the brief ("elapsed duration times 1000 over distance", matching Garmin
  `averageSpeed` = distance / timer time); noted, not a defect.
- `main` has since moved to `f98330b6` with two M6.10 orchestrator commits (registry.yaml + brief)
  outside this group's 15-file scope; the group's work ends at `bd43460`, which is what this round
  reviews.
### Not reviewed
- `make test-client` (full 962-test client sweep), `make visual`, `make check`, `make check-task` —
  not re-run (tool-call cap); relied on the implementer's captured green output plus my no-PNG check
  and targeted re-runs. The M6.18 visual `weeklyEmpty` fixture was not re-read.

## Round 2 — f98330b (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.18):** GO
**TASK (M6.9):** GO
**TASK (M6.8):** GO
**Experiment:** I inspected `git diff bd43460..HEAD --stat` and `--name-status` at re-check HEAD
`f98330b6f646939026a549ddc2b1f03c5c1afe53`; I expected the two M6.10 orchestrator commits to touch nothing in
the group's 15-file scope. They did not: exactly two files changed — `A docs/features/briefs/M6.10.md` (new,
+196) and `M docs/features/registry.yaml` (4 lines). The registry diff is one hunk on the M6.10 row only
(`depends_on: []` to `depends_on: [M6.9]` plus an appended dependency note); the M6.8, M6.9 and M6.18 rows are
byte-identical to bd43460 (tier T1, status in-progress, `depends_on: []`, no other field moved). The M6.10
brief only references M6.9 (scalar-version ordering; "M6.10 runs after M6.9") and edits no scoped file.
`git status --porcelain` is clean but for the untracked run directory. No code, test or doc inside the scope
changed since bd43460, so round 1's experiment (neutering all six production fixes to the claimed reds; HEAD
green) stands for the code and was not re-run; the scratch worktree needed no mutation this round.
### Findings
1. none
### Done-when
- M6.18, M6.9, M6.8 Done-when items — met: each was verified item-by-item at bd43460 in round 1;
  `git diff bd43460..HEAD --name-status` shows zero scoped files changed since, so every item still holds at
  f98330b6.
### Observations
- M6.10 now declares `depends_on: [M6.9]` while M6.9 is `in-progress` until this group lands — consistent
  orchestration ordering; no effect on the group's verdicts.
### Not reviewed
- Test re-runs (none needed: nothing code-relevant landed since bd43460); `make check-task` and `make end-task`
  remain the implementer's to run.

## Round 3 — d7f37e1 (re-check of round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.18):** GO
**TASK (M6.9):** GO
**TASK (M6.8):** GO
**Experiment:** I checked `git diff f98330b..HEAD --stat` and `git show --stat d7f37e1` at HEAD
`d7f37e1c13c61ed0c332ef62bdceb8e710a23758`; I expected one file and one inserted line. They held:
`src/Autonomics.Analytics.Tests/StrengthProgressionTests.cs` +1, a `// passes-at-base:` comment directly above the
guard test's `[Fact]`, nothing else moved. I then ran the gate's own waiver detection (`tools/check.py`
`cs_test_methods` + `cs_waived`, imported from the scratch worktree at that HEAD) over the file; I expected
exactly one match — the flagged `CalculateShouldStillAnswerWorkMinutesPerWeekWhenOneMovingTimeIsZero` — waived
True, and two mutations to break it. All held: at HEAD `cs_waived` returned True for that test only; deleting the
comment line in the scratch worktree flipped it to False (the gate would fail `tests-fail-at-base` on the test, so
the comment is load-bearing); moving the comment to a blank line above `[Fact]` also returned False (adjacency is
required — HEAD's placement is exactly right). The test's body asserts `WorkMinutesPerWeek.ShouldBe(11.7m)` for a
3000 s session beside a 0 s one — the M6.8 Done-when — and the reason names M6.8 and the Base sum specifically.
`dotnet test` on Analytics.Tests at HEAD in the scratch worktree: 432/432 passed, so the marker changed no
behaviour. Round 1's neutering experiment covers the production code and nothing but this comment landed since,
so it stands un-re-run.
### Findings
1. none
### Done-when
- M6.18, M6.9, M6.8 — met: carried from rounds 1-2 (each item verified at bd43460; no scoped file changed at
  f98330b). The only change since is d7f37e1, the gate-sanctioned `passes-at-base` marker on the M6.8 guard test:
  the gate's own `cs_waived` returns True at HEAD and False under both mutations, and the suite stays green
  (432/432), so `tests-fail-at-base` can no longer fail on this test while nothing else regressed.
### Observations
- none
### Not reviewed
- `make check-task` / `make check-batch` (forbidden to the falsifier); the implementer re-runs them after this
  round. The full client sweep and visual check were not re-run (unchanged since round 1).
