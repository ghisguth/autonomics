# M6.10 — falsifier

## Round 1 — f95270f6 (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** In `/tmp/autonomics/Autonomics/worktrees/falsify-M6.10` at HEAD (261/261 green) I neutered
`HoldEnd` (`!Running` -> `false`, stops never end a hold): 2 tests failed (tests 1 and 2, the
between-records stops). Then I changed the state-advance condition from `<=` to `<` (a stop at a record's
second no longer applies to that record): 3 tests failed (test 3, the record taken while stopped). Both
mutations went red on exactly the new pause tests; `git restore` returned the worktree clean.
### Findings
none
### Done-when
- Six new tests after `ZonesShouldSkipAGapOverFiveMinutes` — met: the diff shows all six with the brief's
  samples, events and expected arrays, fully qualified `Dynastream.Fit` enums and AAA comments; they pass at
  HEAD and the claim's red run shows them failing at Base.
- Garmin.Tests green incl. goldens — met: `dotnet test src/Autonomics.Garmin.Tests/Autonomics.Garmin.Tests.csproj`
  in the worktree -> total 261, failed 0, succeeded 261.
- No `src/**/Baselines/` change — met: `git diff 71ce85ac..f95270f6 --stat -- 'src/**/Baselines/'` prints nothing.
- `make check` green — met per claim (GREEN); `make check-task` is the implementer's next step after this verdict.
- Report contents (version 3, paused-activity drop, production reprocess note) — the report is not in the run
  dir yet; checked at `make end-task`, not blocking here.
### Observations
`FitReader.cs` lists six deprecated/invalid event types explicitly before `_ => null` to satisfy IDE0072/CS8524;
semantics identical to the brief, a harmless forced deviation.
### Not reviewed
Component tests (`ActivitiesComponentTests` version 3) not re-run in the worktree; the claim's run and the
single-line assertion diff cover it.