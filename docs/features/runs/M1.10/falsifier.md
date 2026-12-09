# M1.10 — falsifier

## Round 1 — f383523 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the worktree I made the thirds use the clean weights sorted by value instead of in session order
(`StrengthProgression.cs`, `clean = ...Select(r => r.Weight!.Value).Order().ToList()`); I expected the thirds tests to
go red; all 30 `StrengthProgressionTests` stayed green (and `StrengthComponentTests`' only delta is an ascending
20 -> 25 pair, so it cannot see it either). Under that mutant a regressing exercise (40, 38, ..., 30 kg) reports a
positive delta.
### Findings
1. The chronological order of the first/last thirds, the point of a progression delta, is unproven: every thirds and
   delta test (`CalculateShouldCompareTheMediansOfTheFirstAndLastThird`, the unit-slip test, the even-window test, the
   leg-curl test, the n < 3 test) feeds weights that are already ascending in session order, so sorting by weight is
   indistinguishable from session order. — mutate as above, then
   `dotnet test src/Autonomics.Analytics.Tests -- --filter-class '*StrengthProgressionTests'` -> total 30, failed 0
   — smallest fix: one test with a non-monotonic or descending series, e.g. `Weighted("Press", 40, 38, 36, 34, 32, 30)`
   -> `firstThirdKg 39.0`, `lastThirdKg 31.0`, `deltaKg -8.0` (and ideally a value out of order such as
   `30, 40, 35, ...` so the window is visibly the first k sessions, not the k lightest).
### Done-when
- `StrengthProgressionTests` — met: re-run at f383523, total 30 failed 0; covers outlier rule (slip, MAD 0 step,
  n < 3), even/odd medians, c = 1, 2, 5, 6, 9, duplicate exercise, same-day sessions, noise categories counted in the
  session but not the matrix, bodyweight vs absent. (Proof gap on ordering: Finding 1.)
- `StrengthComponentTests` — met: re-run, total 8 failed 0 (200 payload, inclusive range, 400 x5, 503 without DB).
- `WireContractTests` and `wireContract.test.ts` — met: re-run, 3/3 and 37/37 passed.
- Real archive check — met as quoted in the claim (22 sessions, 247128.1, 9/10/1/1/1, one outlier 77.0 kg, delta 4.7);
  not re-run by me (needs the app against local Postgres).
- API.md §6, ANALYTICS.md §6, DATA-MODEL.md:132 — met: diff updates all three per D1 = A and D2 = A. `make check` per
  the claim; `make check-task` runs after the stamp.
### Observations
- The outlier boundary `>` vs `>=` is not pinned by a test (no case sits exactly on the bound); harmless at real data.
- `/api/strength` inherits DateRange's 3660-day cap; API.md states it, the brief did not mention it. Consistent with
  the other range routes.
- Worktree builds need the `/private/tmp/...` path (under `/tmp/...` the `.editorconfig` sections do not match and
  SA1633 fires); a tooling note, not this task.
### Not reviewed
- Real archive run not reproduced; store query plan / performance on a 10-year range not measured.

## Round 2 — d5f7c90 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree at d5f7c90 I re-applied the round 1 mutation (clean weights `.Order()`ed by value); I
expected a red test; `CalculateShouldFollowSessionOrderForAFallingLift` failed (total 33, failed 1). I then mutated the
outlier test `> bound` to `>= bound`; `CalculateShouldFlagOnlyBeyondTheBound(135)` failed, and so did one thirds case
(total 33, failed 2). Both restored; unmutated HEAD: total 33, failed 0.
### Findings
none
### Done-when
- `StrengthProgressionTests` — met: total 33 failed 0 at d5f7c90; session order now pinned (Finding 1 of round 1
  closed), outlier bound pinned.
- The rest are unchanged since round 1 (d5f7c90 touches only `StrengthProgressionTests.cs`; no production change):
  `StrengthComponentTests` 8/8, `WireContractTests` 3/3, vitest 37/37, docs updated; `make check-task` runs after
  the stamp.
### Observations
none
### Not reviewed
- Real archive run not reproduced (as in round 1).
