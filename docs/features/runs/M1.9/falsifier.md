## Round 1 — 3b019e6 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the falsify worktree I mutated the verdict thresholds in `RunComparisons.cs` one at a time and ran
`RunComparisonsTests` (53 tests; the unmutated control passed 53/53). I expected each change to the brief's formulas
to turn a test red. Five survived with 53/53 green: (a) steady state `Math.Abs(pace) <= Step` -> `< Step`;
(b) `pace < -Step` -> `pace <= -Step`; (c) `return (pace > Step` -> `(pace >= Step` in regressing; (d) every
`pace < -Step` / `pace > Step` -> `pace < 0m` / `pace > 0m`, which removes the 2 s/km dead band entirely; (e) peak
`fastest <= -Step` -> `fastest < -Step`. Others went red as they should: peak `Math.Abs(fastest) < Step` -> `<= Step`
(2 failed), easier `AvgHrBpm <= -1m` -> `< -1m` (1 failed), easier `AvgRespiration <= -1m` -> `< -1m` (1 failed).
### Findings
1. The steady-state pace threshold (2 s/km) is never tested. Every steady-state verdict row uses a pace delta of -50,
   0 or +50 s/km (speeds 4/5 m/s), so dropping the threshold to 0 or flipping `<`/`<=` at ±2 changes no result. The
   brief makes the pace dead band (`|d_pace| <= 2` equal pace, `< -2` faster, `> 2` slower) the core of the
   steady-state rules, and the caller asked for exactly these boundaries. Shown by: mutation (d)
above (perl substitution
   on the worktree, then `dotnet test --project src/Autonomics.Analytics.Tests -- --filter-class "*RunComparisonsTests"`
   -> total 53, failed 0). Smallest fix: add `CalculateShouldJudgeASteadyStateTypeOnPaceAndHeartRateWithRespiration`
   rows with speeds that give exact paces: 125 -> 100 m/s (pace 8 -> 10 s/km) is exactly +2, 16 -> 15.625 m/s
   (62.5 -> 64) is +1.5, 10 -> 9.765625 m/s (100 -> 102.4) is +2.4, and the reverse pairs give the negative deltas.
   Give each row an HR that separates the
   branches (for example d_pace = +2 with d_hr = -2 -> improving, d_pace = +2.4 with d_hr = -2 -> easierAtSlowerPace,
   d_pace = -2 with d_hr = 0 -> mixed, d_pace = -2.4 with d_hr = 0 -> improving).
2. The peak boundary `fastest1kS <= -2` (inclusive) is not pinned: mutation (e) survives. No row has d_1k = -2 exactly
   with max HR within limits. Smallest fix: row `[InlineData(200, 198, 170, 170, RunComparisonVerdict.Improving)]`.
### Done-when
- RunComparisonsTests: 8-type basis, N = 2/5/6/8/9 windows, null on session 0 of 6, z4 null, group order, every branch
  present — met for the listed cases (I re-ran 53/53 green); the threshold values are not pinned (Finding 1 and 2,
  CODE).
- RunComparisonsComponentTests: runs and non-runs, inclusive range (seeded before/after days excluded, total 4), 400
  for missing/bad/reversed/too long, 503 without DB, name absent from the body — met by reading; not re-run (Postgres
  fixture).
- WireContractTests and wireContract.test.ts — vitest `src/api/wireContract.test.ts` re-run: 32 passed. C# side not
  re-run.
- Real archive check — taken from the claim (36 runs: 6/2/8/14/4/2 in enum order, aggregate deltas only); not re-run
  (the app is stopped; no deploy for the falsifier).
- API.md §6 and ANALYTICS.md §5 — updated; the rules in the docs match the code (`<=`/`<` signs, `k = N / 3`, null
  stays null, name never returned). `make check-task` is for the implementer after GO.
### Observations
- The `StorageServiceCollectionExtensions` change (the container now owns `NpgsqlDataSource`) is within the brief's
  "registration" scope and the claim discloses it. Nothing else resolves `NpgsqlDataSource`, so the factory is safe.
- The controller checks for a store before it checks the range (no DB plus a bad range gives 503). That is the same
  order as `RollupsController`.
- The XML doc of `RunFacts.WorkoutType` and the test helper are fine. The summary formats the rounded delta
  ("+0.0;-0.0;0.0"), as the claim says.
### Not reviewed
C# WireContractTests and component tests were not re-run. The mutations ran with analyzers off
(`-p:RunAnalyzers=false`) because the /tmp worktree build trips SA1633 on untouched files; this has no effect on test
results.

## Round 2 — 25a6798 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I checked out 25a6798 in the falsify worktree and re-applied the round 1 mutations
to `RunComparisons.cs`
one at a time, running `RunComparisonsTests` after each. The control was unchanged code: 81 tests, 81 passed. Every
mutation went red: (a) `Math.Abs(pace) < Step`, 3 failed; (b) `pace <= -Step`, 1 failed; (c) regressing
`pace >= Step`, 2 failed; (d) pace threshold set to 0 everywhere, 6 failed; (e) peak `fastest < -Step`, 1 failed.
I also tried four new mutations on the lines the fix touched, and all went red: easier `pace >= Step` (1 failed),
improving `!(avgHrBpm >= Step)` (2 failed), peak `fastest > Step` (3 failed), peak `maxHrBpm <= -2m` (1 failed).
### Findings
none
### Done-when
- RunComparisonsTests: the steady-state pace edges (±1.5, ±1.9, ±2, ±2.1) and the peak fastest-1 km edges (±1.9, ±2)
  are now pinned through the public `Judge`. I checked all 28 new rows by hand against the brief's formulas and every
  one matches. `Calculate` routes through the same `Judge`, so the pinned function is the one in production.
- The other items are unchanged since round 1 (component, wire contract, archive check, docs).
  `make check-task` remains for the implementer.
### Observations
- `RunComparisons.Judge` is now public on the Analytics class. It is not a DTO or route change, so the wire contract
  is unaffected.
- The fix message says no two exact speeds give a pace difference of exactly 2. They do: 125 m/s and 100 m/s give
  8 and 10 s/km. This does not matter now that `Judge` is tested directly.
### Not reviewed
The C# component tests and WireContractTests were not re-run. The mutations ran with analyzers off, as in round 1.
### Deviations judged (coordinator's request)
- The `NpgsqlDataSource` factory registration (`StorageServiceCollectionExtensions.cs`) is accepted. It sits in the
  brief's Storage "registration" scope. Nothing else in `src` or `tools` resolves `NpgsqlDataSource`, and the EF factory
  gets the same singleton through `sp`, so the behaviour is the same apart from the host now disposing the pool. That
  disposal is the stated purpose: the component suite was exhausting the Postgres connection limit. It has no
  deterministic red test, and that is acceptable for a resource-lifetime fix that the claim discloses.
- Removing `IRunComparisonStore` in the test factory's no-database mode is accepted. It mirrors the existing
  `IRollupStore` line. Without it, the store would resolve against a removed `IDbContextFactory` and the request would
  fail with 500 instead of 503. `GetComparisonsWithoutADatabaseShouldAnswer503Async` depends on it.
- The redundant `WorkoutType != null` and date filters in `RunComparisonStore` are accepted. They are only a query
  optimisation: the calculator filters the same way and is tested on its own. `RollupStore` uses the same pattern. No
  red test is possible because the filters cannot be observed.
The falsify worktree is clean at 25a6798. All mutations were reverted.
