# M6.12 — falsifier

## Round 1 — a77538af (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** Four one-line mutations in the scratch worktree `falsify-M6.12`, each run against its own test.
(A) Pointer boundary `overnightDates[pointer] <= date` → `<` in `ReadinessThrottle.cs`:
`LatestOvernightDateShouldBeTheNewestDayWithAnOvernightValue` went red with
`[null, null, 3/6, 3/7, 3/7]` vs expected `[null, 3/6, 3/7, 3/7, 3/7]` — a judged day with its own data loses
its date; the other 34 tests pass (they do not touch the field). (B) Card guard `<` → `<=` in `ThrottleCardView.tsx`:
the card test's "stays quiet" half went red — the fresh fixture (`latestOvernightDate` == `date`) rendered the line.
(C) Strip toggle → `onSelectDay(day.date)` in `ThrottleStripView.tsx`: the StripView test went red, receiving
`"2026-10-16"` where `null` was expected. (D) Derivation → cache the last found day so a selection leaving the
range keeps its preview (the exact behaviour the clause forbids): the whole `src/throttle` suite stayed green,
38/38 — that clause has no test (finding 1). Expected red on A/B/C; got red. Expected silence on D; got silence.
All mutations restored; worktree `git status --porcelain` empty.

### Findings
1. Proof gap on one sub-clause, not verdict-changing: the Done-when clause "a selection whose date leaves the
loaded range disappears" has no test. Mutation D above (stale preview persists after the day leaves the range)
leaves `npx vitest run src/throttle` green, 38/38. No test changes the date range while a day is selected, and
the brief's own mock answers every history URL with `[greenDay, redDay]`, so a range change that drops the day
is not expressible in the prescribed test setup. The code itself is correct: it is the brief's design-section
derivation (`selected = days.find(...) ?? null`) verbatim, with the comment the design prescribes. Not a NO-GO
because the Done-when delegates proof to the listed tests ("see below"), the brief's test plan — which prescribes
every mock branch — deliberately omits this test, and the implementer delivered exactly the contracted tests with
real red-first proofs. Smallest fix if the architect wants it covered: make the history mock range-aware and add
one test — select a day, re-render on a range that excludes it, assert the preview is gone.

### Done-when
- Item 1 (`latestOvernightDate` on both routes, null when the range has none): met — re-ran
`dotnet test src/Autonomics.ComponentTests --filter-class Autonomics.ComponentTests.ThrottleComponentTests` →
19/19; the new test nulls the newest row's three cells but keeps `HrvStatus="BALANCED"`, so it also proves a
status-only day does not count. Golden baseline `api-throttle-history.json`: 21 days, all carry the field, and
the dataset's missing day 2026-11-26 points back at 2026-11-25 (pointer boundary in golden data).
`ApiGoldenSnapshotTests` re-run → 14/14. Null case proven by the analytics unit test (range with no overnight
value → all null).
- Item 2 (caution line in `text-caution` only when strictly older; verdict unchanged): met — the card test asserts
text "Overnight data through Wed, Oct 14" (Amendment: the fixture's date, not the judged day), class `text-caution`,
heading and directive unchanged in the stale render, and absence via `queryByTestId` on the fresh fixture; the guard
compares ISO strings with `<`, never parses; mutation B proves the guard is load-bearing.
- Item 3 (strip cells buttons; preview with settings; "Viewing"/"Back to today"; Tab/Enter/Space; toggle; selection
leaving range disappears): met in behaviour — buttons carry `aria-label`/`aria-pressed`, Tab-focus and Enter
activation asserted, toggle asserted (mutation C), preview asserts settings flow (`60d base 50.1` can only render
when the settings fetch succeeded); `strip-grid` lost `aria-hidden`, the old test was changed not deleted, the
sr-only table is untouched. The "leaves the range" clause is implemented per the brief's verbatim derivation but
untested — finding 1.
- Item 4 (red-first `ReadinessThrottleTests.LatestOvernightDateShouldBeTheNewestDayWithAnOvernightValue`): met —
the test exists and asserts newest-with-value, own-data day, and all-null range; red at BASE is structural (the
member does not exist there → CS1061); re-ran
`dotnet test src/Autonomics.Analytics.Tests --filter-class Autonomics.Analytics.Tests.ReadinessThrottleTests` →
35/35.
- Item 5 (`make visual` green, no baseline change): met — re-ran `make visual` → exit 0, 76 passed, 20 skipped;
`git status --porcelain` empty afterwards. Fixtures keep `latestOvernightDate` equal to each day's date in both
`buildHistory` branches; `throttleUnknownToday` pinned to `defaultRange.to`; `throttleRedToday` inherits the fresh
`throttleToday`. No PNG added or changed since BASE.
- Item 6 (`make check` then `make check-task` green): `make check` GREEN at HEAD per the claim (falsifier does not
re-run it); `make check-task` runs after this round per process. Supporting re-runs: wire-contract C# test 1/1
(`--filter-method ...WireContractShouldMatchTheModels`), throttle+wire vitest 6 files / 97 tests, full client suite
74 files / 1008 tests — all green at HEAD.

### Observations
- Both disclosed deviations are forced and honest: the commit-plan deviation (wire-lock files ride in commit 1
because `WireContractShouldMatchTheModels` locks models↔`wireContract.json` and `Descriptor<ThrottleDayDto>` locks
json↔types↔descriptor↔fixtures, so a commit 1 without them would contain a known-failing test), and the visual
fixture pin of `throttleUnknownToday` (the inherited value, `defaultRange.from`, is strictly before the overridden
`date` and would render the caution line in the empty shot, breaking "no baseline change").
- `WireType` maps `DateOnly?` to `"string | null"` via `Nullable.GetUnderlyingType`, so the new wireContract.json
entry matches the generator's convention rather than a hand-written guess.
- The preview wrapper puts "Viewing …" and "Back to today" in a flex div rather than the brief's literal
`<p>` + `<button>` siblings; Done-when wording is met, layout-only difference.
- Scope: the 18 changed files are exactly the brief's Touch list plus the Amendment's two API golden baselines;
nothing in the Do-not-touch list appears in the diff; no analyzer suppression, no `check.toml`/`check.py` edit,
no hardcoded external host.

### Not reviewed
- `make check` and `make check-task` (rules: the former is claimed green and not re-run by the falsifier; the
latter runs after this round).
- Red-first-at-BASE executions accepted from diff structure (the member and the tests are absent at BASE), not
re-executed at BASE.
- Markdown export / `ExportData` consumption of the DTO: the property is optional and no export baseline changed;
covered by the claim's `make check`, not independently re-run beyond the suites above.
