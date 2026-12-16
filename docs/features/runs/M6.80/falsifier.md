# M6.80 — falsifier

## Round 1 — 7b2d4743 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I put the review's sleep denominator back to the week's day count (the old `DaysWithData` rule); I
expected the C# sleep case and the api-weekly golden to go red, and both did, green again after `git restore`. The SPA
sleep test cannot go red from a server mutation — the strip keeps no sleep math (the task's goal) — so I proved it
non-vacuous from the strip side. Then I tried the defect class's other path, the no-sleep early return, `null` → `0m`;
it survived everywhere. That is the one finding.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | NightlySleep: /nights.Count → /days.Count | fix: WeeklyRollups.cs:121 (Done-when 2) | caught: sleep test red |
| E2 | E1 under the golden gate | gate: api-weekly.json | caught: api-weekly red (1/20); 20/20 clean |
| E3 | E1 vs the SPA sleep test | Done-when 7 (SPA side) | equivalent: strip keeps no sleep math |
| E4 | strip: sleep tile value from metric.change | fix: WeeklyReviewStrip.tsx:24 | caught: sleep test red |
| E5 | headingId = useId() → "weekly-review" | fix: WeeklyReviewStrip.tsx:36 | caught: useId test red |
| E6 | SummaryPage: review prop → review={null} | fix: SummaryPage.tsx:30 | caught: wiring test red |
| E7 | Rounding.Round dropped from Value; < 2 → < 1 | fix: WeeklyReview.cs:51,21 | caught: rounding + null-window red |
| E8 | full Analytics.Tests at clean HEAD | Done-when 1 (digest unchanged) | caught: 586/586 green |
| E9 | wireContract.test.ts + App.test.tsx; WireContractTests | Done-when 5 | caught: 110/110, 3/3 green |
| E10 | NightlySleep: no-nights null → 0m | bug class: no-sleep path (Done-when 2) | escaped: 7/7, 586/586, 20/20 green |

### Findings
1. Done-when 2's "null when no day has sleep" is unpinned on the production path: mutating
   `NightlySleep`'s `nights.Count == 0 ? null` to `? 0m` (WeeklyRollups.cs:121) keeps
   `dotnet test --project src/Autonomics.Analytics.Tests --filter-class '*WeeklyReview*'` at
   7/7, and Analytics 586/586 and the golden 20/20 green. The null tests hand the dictionary
   straight to `WeeklyReview.Calculate`, bypassing `NightlySleep`; the two Calculate-based
   tests always have sleep. — smallest fix: add one fact running `WeeklyRollups.Calculate`
   over a full week with no `SleepS` day and assert the review's sleep metric is null in
   value/change (mean from the baseline weeks that have sleep); red under `0m`, green as is.

### Outside the change
none

### Done-when
- review next to digest, six metrics, null < 2 full weeks, rounding, shared Window — met:
  code read; E1/E7/E8/E9; golden carries review
- nightly sleep over nights that have sleep, never `DaysWithData`, null when no sleep —
  behaviour met in code; the null clause is unpinned (E10 escaped, finding 1)
- tests red at Base, green after — met at HEAD by my runs (WeeklyReview 7/7, strip 6/6);
  Base red not reproduced (files absent at Base), the claim's output is internally consistent
- strip renders `review`, no window/baseline/sleep math, `useId`, week-to-date from `weeks` —
  met: code read; E4/E5/E6
- wire locked both sides, golden re-accepted — met: E9; golden carries review; E2 proves it moves
- the two verdict commands green — met: `--filter-class '*WeeklyReview*'` 7/7;
  `npx vitest run WeeklyReviewStrip.test.tsx` 6 passed (worktree, physical path)
- falsifier experiment — met: the denominator mutation reddens the C# sleep case and the golden;
  the SPA test is proven non-vacuous via E4 (E3's literal reading is impossible by design)
- `make visual` green, no PNG changed — met by claim + fixture analysis (every fixture day with
  a row has `sleepS`, so `reviewOf` equals the old derivation); `make visual` not re-run (cost)
- `make check` then `make check-task` — the implementer's gate after this round; the claim shows
  `make check` GREEN per commit; not re-run here per the falsifier role

### Observations
- The brief's experiment expects the SPA sleep test to go red from the server-side mutation; at
  HEAD that is impossible by design (the strip keeps no sleep math) — both sides are proven
  non-vacuous (E1/E4).
- `baselineWeeks` can never be 0 in practice (`full.Count >= 2` implies a week before W); the
  0–4 range is vacuous at 0.

### Not reviewed
`make visual` (playwright, cost), `make check`/`make check-task` (implementer's, after this
round), full `npm test` (affected files run instead). The Base-red runs were not reproduced;
the claim's red outputs are internally consistent.

## Round 2 — 022a1cf5 (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-ran Round 1's escaped mutation — `NightlySleep`'s `nights.Count == 0 ? null` → `? 0m`
(WeeklyRollups.cs:121) — in my scratch worktree at 022a1cf5; I expected the new
`SleepShouldBeNullWhenNoDayHasSleep` to go red; it did (`sleep.Value should be null but was 0m`,
1 failed / 7 passed), and clean HEAD is 8/8 green. The fix pins exactly the branch that escaped.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `NightlySleep`: `nights.Count == 0 ? null` → `? 0m`, then `dotnet test … --filter-class '*WeeklyReview*'` | bug class: no-sleep path (Done-when 2) | caught: `SleepShouldBeNullWhenNoDayHasSleep` red (`Value should be null but was 0m`); 1 failed / 7 passed |
| E2 | clean 022a1cf5, same `--filter-class '*WeeklyReview*'` run | Done-when 6 (verdict command) | caught: 8/8 green |
### Findings
none
### Outside the change
none
### Done-when
- nightly sleep over nights that have sleep, never `DaysWithData`, null when no sleep — met: the null
  clause is now pinned on the production path (`WeeklyRollups.Calculate` → `NightlySleep`); E1 red under
  `0m`, E2 green clean. Round 1 finding 1 (the escape) is closed.
- the two verdict commands green — met at 022a1cf5:
  `dotnet test --project src/Autonomics.Analytics.Tests --filter-class '*WeeklyReview*'` is 8/8 (E2);
  the SPA `vitest` run was met in Round 1, untouched by this test-only diff.
- the other Done-when items — met in Round 1 and unchanged: `git diff 7b2d474..HEAD --stat` is
  `WeeklyReviewTests.cs` +20 (the new test) and `registry.yaml` +1 (a `rejections: {tests: 1}` bookkeeping
  line); no PNG, no analyzer suppression, no `check.toml`/`check.py` edit, no external API host.
### Observations
- The sleep mean's "null weeks skipped" mixed case (some baseline weeks without sleep, some with) is not
  directly pinned — only the all-null (new test) and all-present
  (`SleepMeanShouldBeTheMeanOfWeeklyNightlyMeansNeverPooledNights`) cases are. Pre-existing, correct by
  interpolation, class `tests` at most, and outside this fix's changed lines. Informational only.
### Not reviewed
`make visual`, `make check`/`make check-task` (the implementer's gate after this round); the full Analytics
suite (the new test is self-contained with no shared state; the WeeklyReview class is the relevant scope).