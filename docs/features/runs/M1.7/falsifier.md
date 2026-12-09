# M1.7 — falsifier

## Round 1 — 2a1dc9b (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** In the falsify worktree I added a unit test classifying a run with the rule
`{ name: "Huge", workoutType: sprint, maxDistanceM: 1e30 }`, a value `SettingsValidator` accepts (it checks only
`min > max`). I expected the run to match. Instead `RunClassifier.Classify` threw `System.OverflowException` (value too
large or too small for a Decimal) at `RunClassifier.InRange` (`(decimal)high`, RunClassifier.cs:66). I also
mutated three lines one at a time (IsRun without the `typeKey == "running"` branch, elevation per km without the /1000,
zone `>=` changed to `>`). Each turned tests red: 12 failures in ActivityProjectorTests and RunClassifierTests.
### Findings
1. A rule that the settings validator accepts can break every activities reprocess. `InRange` casts the rule's
   `double` bounds to `decimal`. Any |bound| > ~7.9e28 (e.g. `maxDistanceM: 1e30` used as "no limit", or
   `-1e30` as a minimum) throws `OverflowException`. `ActivityProjection.ReprocessAsync` then fails for every
   activity, and so does any path that projects activities after a sync. The brief forbids touching
   `SettingsValidator`, so the fix has to go in the classifier. Shown by the throwaway test `FalsifyHugeMax` in
   `/tmp/autonomics/Autonomics/worktrees/falsify/src/Autonomics.Analytics.Tests/RunClassifierTests.cs`
   (`dotnet test --project src/Autonomics.Analytics.Tests -- --filter-method "*FalsifyHugeMax*"`). Smallest fix:
   compare in `double` (`(double)number >= low`, `(double)number <= high`) or clamp the bound before the cast, and add
   a unit test with a ±1e30 bound.
### Done-when
- Migration, CHECK over the 8 wire names, `workout_rule`, Version 2, DATA-MODEL §4 and §7, API §6: met. I read the
  diff. Local `schema_migrations` has 20261209000400, and `projector_version` is min 2, max 2 over 1,493 rows.
- RunClassifierTests covering each predicate, nulls, order, structuredWorkout, non-run, no match, and regex timeout:
  met (tests read; my three mutations went red).
- POC-label and word-boundary table, including the unnamed 22 km trail run → longZ2: met (tests present: `Baseline`
  and `Along Ridge` → other).
- Archive counts: met. I ran `psql … -c "select workout_type, count(*) from activities group by 1"` and got null 565,
  other 340, longZ2 251, trail 189, baseRecovery 66, threshold 40, intervals 33, sprint 6, vo2max 3, the same as the
  brief. I did not re-run the 173-of-173 POC comparison; the claim's figure is taken as given.
- ActivitiesComponentTests PUT-rule-then-reprocess case: present in the diff. Not run by me: component tests need the
  heavier harness.
- ANALYTICS §4 semantics, workoutId definition, rule-change rule, and why name rules come first: met (diff read).
- `make check` then `make check-task`: `make check-task` comes after this verdict, by the workflow.
### Observations
- The brief said SchemaMappingTests already parsed `ALTER TABLE ... ADD COLUMN`. The implementer added that parsing
  and reported the change. It is in scope because the test would otherwise fail.
- A falsifier worktree under `/tmp` builds only when entered as `/private/tmp/...`. Through `/tmp` the build shows
  SA1633 errors, probably because the `.editorconfig` path match fails. This is an environment note, not a task defect.
### Not reviewed
I did not run the component tests (ActivitiesComponentTests, SettingsComponentTests) or the POC 173/173 comparison
script. I did not mutate `ActivityProjection` to pass the default rules instead of the saved ones; the implementer
claims that mutation went red.

## Round 2 — 886bd7e (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I put back round 1's defect, the `(decimal)low` / `(decimal)high` casts in `RunClassifier.InRange`, at
886bd7e in the falsify worktree. I expected the new `ClassifyShouldCompareBoundsBeyondTheDecimalRange` to fail. Both
of its cases (bound 1e30 and -1e30) went red with `OverflowException`. With the fix restored, all 184 analytics tests
pass, the inclusive-boundary cases included (18000 / 17999.9, 5000 / 5000.1).
### Findings
none
### Done-when
- Round 1 finding (a bound beyond the decimal range throws): fixed. The bounds are compared as doubles, and the
  ±1e30 test fails without the fix.
- Other items: unchanged since round 1 (met). `make check-task` comes after this verdict, by the workflow.
### Observations
- Comparing as double leaves the inclusive edges as they were: a meta decimal such as 5000.1 converts to the same
  double as the rule's 5000.1 literal.
### Not reviewed
Same as round 1: the component tests, the POC 173/173 comparison, and a mutation of the rules passed in
`ActivityProjection`.
