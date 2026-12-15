# M4.37 — falsifier

## Round 1 — 4c0b8d51 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I ran the brief's 7 falsifier mutations in a scratch worktree, expecting each to turn its test red.
Six of the seven went red as promised. My added probe — moving the throttle's `CurrentDay` out of the `date`-blank
`else`, the exact negation of "the throttle reads the newest day only when `date` is blank" — stayed green across all
28 throttle component tests, so the explicit-date contract is unproven (finding 1).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `CurrentDay` returns `today` always | Done-when 1 (brief exp. 1) | caught: theory row 2026-12-16 red (1 failed, 4 passed); component test red at the post-upsert date |
| E2 | `CurrentDay` uses `newestRawDay > today` | Done-when 1 (brief exp. 2) | caught: theory row 2026-12-17 red (1 failed, 4 passed) |
| E3 | drop `database == Reachable` from the status guard | Done-when 3 (brief exp. 3) | caught: `GetShouldNotReadTheNewestDayWhenTheDatabaseIsUnreachableAsync` red |
| E4 | drop the status `catch` | Done-when 3 (brief exp. 4) | caught: `GetShouldReportTheHomeDayWhenTheNewestDayReadThrowsAsync` red |
| E5 | export Today back to `_calendar.Today` | fix: ExportService.cs:56 (brief exp. 5) | caught: component test export assertion red |
| E6 | `currentDay` returns `serverToday ?? home` | Done-when 5 (brief exp. 6) | caught: `range.test.ts` "2026-12-17" case red (1 failed, 37 passed) |
| E7 | remove `ServerTodayContext.Provider` from TimeZoneGate | Done-when 5 (brief exp. 7) | caught: new TimeZoneGate it red (1 failed, 7 passed) |
| E8 | `useToday` returns plain `today` | fix: useToday.ts:27 | caught: new TimeZoneGate it red (1 failed, 7 passed) |
| E9 | throttle applies `CurrentDay` even when `date` is given | Done-when 2 ("only when `date` is blank") | escaped: CalendarComponentTests 8/8 and ThrottleComponentTests 20/20 green under the mutation |
| E10 | `wireContract.json` minus the `today` line | Done-when 4 (gate) | caught: WireContractTests red |
| E11 | `types.ts` minus `today` | Done-when 4 | caught: `tsc -b` TS2353/TS2339 in 6 files |
| E12 | HEAD component test run on BASE (b7b9f65a) sources | Done-when 8 (Red first) | caught: `ShouldAssertException` date should be "2026-12-16" but was "2026-12-15" |
| E13 | reason only: drop `_raw is not null` from the status guard | Done-when 3 | equivalent: `raw` is registered iff a connection string exists, and `Reachable` implies one, so the state `raw == null` with `Reachable` cannot occur |
### Findings
1. Done-when 2's "the throttle reads the newest day only when `date` is blank" is pinned by no test: applying
   `LocalCalendar.CurrentDay` unconditionally in `ThrottleController.GetAsync` (so an explicit
   `GET /api/throttle?date=2026-12-15` answers 2026-12-16 while a raw row dated 2026-12-16 exists) leaves
   CalendarComponentTests (8) and ThrottleComponentTests (20) green; the explicit-date override documented in
   API.md is therefore unproven. — shown by E9 above. — smallest fix: in
   `CurrentDayShouldFollowARawDayDatedTomorrowAsync`, after the upsert, request
   `/autonomics/api/throttle?date=2026-12-15` and assert its `date` is still `"2026-12-15"` (three lines in the
   existing test; it already has the factory, the client and the 2026-12-16 row; E9's mutation makes it red).
### Outside the change
none
### Done-when
- 1 `LocalCalendar.CurrentDay` pure, exact equality — met: code verified; theory 5/5 green at HEAD; E1/E2 pin it.
- 2 throttle + export use `CurrentDay`, blank-only, constructor shapes, doc comments — NOT met: export and
  blank-day behaviour proven (E5, component test), but the blank-only clause escapes under E9 (finding 1).
- 3 `StatusResponse.Today`, Reachable guard, catch filter — met: code verified; E3/E4 pin the guards; component
  test asserts status `today` 2026-12-16; StatusControllerTests 4/4.
- 4 wire contract regenerated, `types.ts` and descriptor — met: E10/E11 pin; `today` sits after `timeZone` in both.
- 5 SPA `currentDay`, `ServerTodayContext`, gate provider, `useToday` — met: E6/E7/E8 pin each line; 119 vitest green.
- 6 six `StatusResponse` literals carry `today` — met: grep lists exactly the 6 literals plus the api/StatusBar
  types; E11 shows `tsc` enforces the line on each.
- 7 docs PROJECT.md Time bullet and API.md rows — met: both present in the diff.
- 8 red first — met: E12 shows the component test red on BASE sources; theory/StatusController reds at BASE are
  compile-level (CS0117/CS1061) per the claim, consistent with the code.
- 9 falsifier experiments — all 7 run, all 7 caught; my E9 opens finding 1.
- 10 visual green, no changed PNG — met on the PNG half (`git diff --stat b7b9f65a..4c0b8d51 -- '*.png'` empty);
  `make visual` itself not re-run (heavy gate, see Not reviewed).
- 11 `make check` / `make check-task` — the implementer's gates after this verdict; `make check` claimed GREEN at HEAD.
### Observations
- The status `_raw is not null` check is defensive redundancy (E13); it matches the brief and costs nothing.
- The status `catch` filter excludes `OperationCanceledException` exactly as the brief says; no test pins the
  exclusion, which is within the brief's test plan.
### Not reviewed
- `make visual` (76 shots) and the full SPA suite (1072 tests) not re-run — heavy gates; the targeted re-runs and
  the diff match the claim's outputs.
- `make check` and `make check-task` — forbidden to me; the implementer runs them after this round.

## Round 2 — 1ec9f5bd (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E9 (the `CurrentDay` mutation) to the falsify worktree at 1ec9f5b; I expected the new
explicit-date assertion to go red; it did: `CurrentDayShouldFollowARawDayDatedTomorrowAsync` failed with
`should be "2026-12-15" but was "2026-12-16"` (1 of 8 red, the other 7 green), while clean 1ec9f5b is 8/8 green.
The blank-only clause of Done-when 2 is now pinned.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E14 | re-applied E9: `LocalCalendar.CurrentDay` applied unconditionally in `ThrottleController.GetAsync` (else-branch removed) | Done-when 2 ("only when `date` is blank") | caught: the fix commit's new assertion red — `should be "2026-12-15" but was "2026-12-16"`; 1/8 CalendarComponentTests red, the other 7 green |
| E15 | CalendarComponentTests on clean 1ec9f5b (mutation restored) | fix: CalendarComponentTests.cs:106-110 | caught: 8/8 green; the explicit-date request is live (it answers `date`), so the new assertion is not vacuous |
### Findings
none
### Outside the change
none
### Done-when
- 2 throttle + export use `CurrentDay`, blank-only, constructor shapes, doc comments — met: the blank-only clause
  (round 1's NOT met) is pinned by E14 (red under mutation, green clean); the rest were met in round 1 (E5, code
  inspection). The fix commit touches no production code.
- Items 1, 3, 4, 5, 6, 7, 8, 10 unchanged from round 1 (the 4c0b8d51..1ec9f5b diff is test-only plus the registry
  `rejections` bookkeeping line); item 9 met: all 7 brief experiments caught, E9's gap now closed; item 11 is the
  implementer's gates after this verdict.
### Observations
- The registry line `rejections: {tests: 1}` is standard bookkeeping (schema note at registry.yaml:16, managed by
  `tools/arg.py:1375-1377`), not scope creep.
### Not reviewed
- Same as round 1: `make visual` and the full SPA suite (heavy gates); `make check`/`make check-task` (forbidden to
  me; the implementer runs them after this round). The implementer's `make check` GREEN at 1ec9f5b is taken on claim.