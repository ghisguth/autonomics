# M6.7 — falsifier

## Round 1 — c041f151 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In a scratch worktree at HEAD I mutated the rule five ways and ran the Analytics suite each time:
removing the high-cap comparison from `IsCapped` (3 red: DumbbellDoubling, RecurringDrop, UnrelatedSlips);
removing the cap guard from the inner j-loop (1 red: CappedCandidateUnflagANeighbour); removing the guard from
the outer i-loop (0 red — a mutation-survival hole); changing the recurrence comparison from `<=` to `<`
(0 red — the boundary equality is not exercised); making the j-loop symmetric (`j = 0`, 3 red). At BASE
804154f the HEAD tests give 4 red (SustainedStepUp, NearEqualCluster, Boundary-33, RecurringDrop), matching
the claim; HEAD Analytics 441/0, ComponentTests 527/0, baselines byte-identical.

### Findings
1. (informational) The outer-loop cap guard has no dedicated test: dropping `IsCapped(w, median)` from
   the i-loop keeps all 441 green, because every capped pair in the suite is also capped on the inner side;
   the Amendment's "neither un-flags itself nor rescues a neighbour" is only half-covered.

### Done-when
- New rule in `Outliers` with named constants and summaries — met: `RecurrenceTolerance`, `HighCap`,
  `LowCap` with `<summary>`, `IsCapped` helper, capped cells skipped in the candidate scan, flags applied
  after the scan; the diff touches only the three Scope files.
- New tests, each failing at Base where noted — met: HEAD tests at BASE give 4 failed / 437 passed, the
  four the claim names; the rest pass at Base by design (they pin behaviour the change must preserve).
- ANALYTICS.md §6 states rule, why, one-session limit and cap — met: synthetic `20 x6, 30 x4` (Δ 10),
  "a single session at a new weight" per the Amendment, the 1.8x/0.55x cap; no real series added.
- Component baselines byte-identical — met: `git status --porcelain -- src/Autonomics.ComponentTests/`
  `Baselines/` empty in my worktree; ComponentTests 527/0.
- No SPA change, no baseline PNG — met: the diff touches only `StrengthProgression.cs`,
  `StrengthProgressionTests.cs`, `ANALYTICS.md`.
- `make check` green — met by the claim (exit 0); the real-data re-run (leg curl Δ +2.5 → -16.0) is
  the report's job at `make check-task`; the run dir has no report yet.

### Observations
- The `RecurrenceTolerance` summary reads awkwardly; informational only.
- The 10 % boundary equality has no test, so a `<` mutation survives.

### Not reviewed
None within the cap; the live-API re-run was not repeated (it needs a deploy, which the falsifier does not run).

## Round 2 — 3602e95b (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** The new commit adds three `// passes-at-base:` comments (3 insertions, 0 deletions, no logic); I tried
to break the markers by running each marked test against BASE production: HEAD test file copied into the BASE worktree,
each test run alone via MTP — all three pass (1/1 each; class run 4 failed / 43 passed with the failures exactly the
four known behaviour tests), so the markers are truthful. HEAD 3602e95b builds 0 errors, class 47/47; marker syntax
matches the gate regex (`//` accepted, tools/check.py:2094) and the repo C# precedent. Comment reasons match the test
bodies (2.2x/0.45x slips; x2 jump at least 1.8x16=28.8 above the 35 % floor; capped 37 cannot un-flag uncapped 35).
### Findings
1. None.
### Done-when
- Diff comment-only — met: `git diff c041f15..3602e95b` is three `//` lines above `[Fact]`, nothing else.
- Markers truthful — met: the three tests pass at BASE 804154f8 individually and in the class run.
- HEAD green — met: StrengthProgressionTests 47/47 at 3602e95b.
### Observations
- `dotnet test` (VSTest handshake) fails on this MTP project in both scratch worktrees with exit 5 and zero tests; I ran
  the test exe directly with MTP `--filter-class` / `--filter-method` instead. Environment-level, seen in both
  worktrees, not a task defect.
### Not reviewed
None; the commit touches only the three comments.
