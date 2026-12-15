# M4.2 — falsifier

## Round 1 — e75de59f (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** Mutated each Done-when clause in my worktree; expected red; eight red, all Done-when commands green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `TopIndex`: order `Reps` before `WeightKg` | Done-when 3 (brief experiment) | caught: BenchPress test red |
| E2 | `Of`: subcategory lookup never matches (key `Nope`) | Done-when 1-2 (brief experiment) | caught: 4 red; Leg Press -> Squat |
| E3 | Extractor: `== SetType.Active` -> `!=` | Done-when 1 | caught: sample test red (9 rest sets) |
| E4 | `ToSet`: drop the duration `decimal.Round` | Done-when 1 | caught: raw float 247.490005... != 247.49m |
| E5 | `Zones`: drop the `profile is null` guard | Done-when 3 (Amendment 2.1) | caught: CS8602 build error |
| E6 | `TopIndex` rank `is > 0m` -> `is not null` | Done-when 3 (Amendment 2.4) | caught: AZeroWeightSet test red |
| E7 | Kind gate widened with `\|\| FitSets is not null` | Done-when 3 | caught: ANonStrengthKind test red |
| E8 | Controller: drop the 404 title's final period | Done-when 4 | caught: NotFound test red |
### Findings
none
### Outside the change
none
### Done-when
- Extractor — met: `--filter-class '*FitStrengthSetExtractorTests'` 3/0; E2-E4 prove the assertions bite.
- ExerciseNames — met: `--filter-class '*ExerciseNamesTests'` 16/0; E2 red on Leg Press, as the brief requires.
- ActivityDetail — met: `--filter-class '*ActivityDetailTests'` 12/0; E1, E5, E6, E7 red.
- ActivitiesComponentTests — met: 19/0, incl. name absence, matched rule, 404, 500 on corrupted `Sha256`; E8 red.
- Golden — met: 19/0; two new baselines exist; the 13 pre-existing pass byte-identical.
- Inventory — met: 100/0; `{activityId:long}` entry, `Build` replacement, guard strips constraints.
- DbOutage (Amendment 2.6) — met: 19/0; `api/activities/90000000011` case present.
- Wire — met: `*WireContractTests` 3/0; `make test-client` 1053/1053; four DTOs + `HrZoneProfileDto` branch.
- Falsifier experiments (brief) — met: E1 and E2 both red, in my own worktree.
- SPA brief none — met: no PNGs in the diff; `make visual` not run, as the brief says.
- Docs — met: API.md, ANALYTICS.md, DATA-MODEL.md:74, PROJECT.md F-402; DATA-MODEL.md:121 now version 2.
- `make check` / `make check-task` — not re-run: the falsifier never runs check-task; the implementer reruns both.
### Observations
- `FitRawSet.cs` is not in the Scope Touch list; it is the internal carrier `FitContent.Sets` needs, in the Garmin/Fit
  area the brief describes. Judged in scope; flagged for the record.
- The strength sample ties on weight and reps within each exercise, so the golden baselines pin `topSet` by
  earliest-only; the ordering rules are covered by the unit tests (E1, E6), not by the golden gate.
- Amendment 2.3 checked: no default rule at Base reads zone seconds; `workoutRule: null` for 90000000010 is what the
  code returns, asserted by the run component test and the run baseline.
### Not reviewed
- The controller 500 paths (missing blob vs `FitDecodeException` catch) and the WorkoutRule pass-through were not
  mutated myself (budget); both tests pin concrete values and ran green.