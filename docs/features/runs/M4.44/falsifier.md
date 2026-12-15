# M4.44 — falsifier

## Round 1 — 103fa8c9 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated the chip map, the scale render gate, the date formatter and the query gate in a scratch
worktree; I expected each to turn its pinning test red; three did, but removing the scale gate left the goal fetch
firing on the tape tab while "asks for no goal on the tape tab" stayed green: its URL filter can never match, so
that Done-when clause is unpinned.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | GoalCard.tsx: losingLean tone caution→good (brief experiment) | Done-when 1 | caught: tone case red; restored |
| E2 | BodyView.tsx: drop the scale-only render gate | Done-when 3 | caught: tape-tab card test red; restored |
| E3 | time.ts: formatDayYear drops the year | Done-when 1 | caught: time.test and ETA test red; restored |
| E4 | BodyPage.tsx: drop the goal query scale gate | Done-when 2 | escaped: tape test still green; restored |
| E5 | checkout BASE + copy the new tests in, run | Done-when 1 | caught: load failure and 5 reds, as claimed |
| E6 | make visual in the repo | gate: baselines | caught: 78 passed; 4 PNGs move, tape ones identical |
### Findings
1. `src/Autonomics/ClientApp/src/body/BodyPage.test.tsx:58-68` "asks for no goal on the tape tab" cannot fail:
   it filters fetch URLs with `url.endsWith("/api/body/goal")` at `:66` while the real request is
   `/autonomics/api/body/goal?date=2026-11-12`, so the filter never matches and `toEqual([])` always passes.
   E4 removed the scale gate: the tape tab fetched the goal (the empty-tape URL-list test went red with the added
   goal URL) and this test stayed green.
   Shows it: in a scratch worktree set BodyPage.tsx to `const goal = useQuery(bodyGoalQuery(to));` and run
   `npx vitest run src/body/BodyPage.test.tsx`.
   Smallest fix: filter with `url.includes("/api/body/goal")`, the predicate `bodyUrls()` uses; then the test goes
   red under the gate removal and stays green at HEAD.
### Outside the change
none
### Done-when
- GoalCard chip map, band clause, rate, ETA, nulls as dashes — met: green at HEAD; E1 and E3 turn map and ETA red.
- BodyPage goal test — main test met (URL with range end + card text, red at base per E5); companion
  "asks for no goal on the tape tab" NOT met: tautological filter, E4 escaped (Finding 1).
- BodyView card above the strip on Scale only — met: green; E2 turns it red.
- client.test goal URL, queries.test key under `bodyResources[0]` — met: green at HEAD.
- time.test `formatDayYear` — met: green; E3 turns it red.
- fixtures.test 16 endpoints and `BodyGoalDto` — met: green at HEAD.
- Brief falsifier experiment in a scratch worktree — met: E1 red as required (worktree named `falsify-M4.44`:
  the harness guard rejects `brief-M4.44`).
- make visual green, spec greps, baselines — met: 78 passed exit 0; `pages.spec.ts:22,37`, `scenarios.spec.ts:32-36`,
  0 in interactions.spec.ts; the four `body-*` PNGs change in the separate tests commit, tape/empty byte-identical;
  each new PNG shows the card above the strip and no identifier.
- make check then make check-task — met per the implementer's gate run (claim: GREEN); not re-run here, the skill
  forbids redoing the gate.
### Observations
- Token check: `grep -En` for raw hex over the changed non-PNG files returns empty.
- The scratch worktree had to be named `falsify-M4.44` (guard), not the brief's `brief-M4.44`; kept for the re-check.
- The tape test's `passes-at-base:` comment stays accurate after the fix: the tape tab never fetches the goal.
- The visual fixture's `leanStatus` "ok" with `leanShare` null is decision (5) of the brief verbatim.
### Not reviewed
none (C# and `wireContract.json`/`types.ts` untouched per `git diff --stat`; make check not re-run, per skill).

## Round 2 — 07b83415 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I removed the scale gate from the goal query in the scratch worktree (round 1's E4); I expected the
fixed `url.includes("/api/body/goal")` filter to turn "asks for no goal on the tape tab" red; it did, printing the
real `/autonomics/api/body/goal?date=2026-11-12` URL, the empty-tape URL test went red with it, and with the gate
restored all 23 GoalCard + BodyPage tests pass.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | BodyPage.tsx: drop the goal query scale gate (round 1 E4 re-applied) | Done-when 2 | caught: tape-tab goal test red with the goal URL; empty-tape URL test red; restored |
| E2 | `npx vitest run src/body/GoalCard.test.tsx src/body/BodyPage.test.tsx` at HEAD | Done-when 2 | caught: 23 passed exit 0; the round-1 gap is green at HEAD |
### Findings
none
### Outside the change
none
### Done-when
- BodyPage goal test (round-1 gap) — met: E1 turns the companion red under the gate removal; E2 green at HEAD.
- All other items — met in round 1; `git diff 103fa8c..701fdf8` is one line in `BodyPage.test.tsx` (in Scope)
  and `07b83415` only adds the registry `rejections` line, so no other code moved.
### Observations
- The fix predicate matches the real query-carrying URL; no other route contains `/api/body/goal`, so no over-match.
- HEAD is `07b83415` (registry bookkeeping on top of `701fdf8`); the code under review is identical to `701fdf8`.
### Not reviewed
none

## Round 3 — 05097632 (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I deleted the new `"/autonomics/api/body/goal": bodyGoal` mapping from the worktree's `App.test.tsx`
and ran the file; I expected the reported GoalCard crash; it came back 2 failed / 24 passed — the mapping is
load-bearing. Restored, 26 pass at HEAD. I re-applied round 1's E4 (drop the goal query's scale gate in
`BodyPage.tsx`); "asks for no goal on the tape tab" and the empty-tape URL test went red printing the real
`/autonomics/api/body/goal?date=2026-11-12`, so the round-1 defect fix still holds at this HEAD.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `App.test.tsx`: delete the `body/goal` map entry (the fix line) | fix: src/App.test.tsx:47 | caught: 2 failed / 24 passed — the exact failure mode the commit fixes; restored |
| E2 | `npx vitest run src/App.test.tsx` at HEAD | Done-when 8 (make check-task green) | caught: 26 passed exit 0, matching the claim |
| E3 | `BodyPage.tsx`: drop the goal query scale gate (round 1 E4 / round 2 E1) | Done-when 2 | caught: tape-tab goal test + empty-tape URL test red with the real goal URL; restored |
| E4 | `rg '?? \[\]'` over ClientApp src: same path-mock pattern in `App.lazy.test.tsx:43`, `dashboard/TrainingSnapshot.test.tsx:23`, `shell/DashboardPage.test.tsx:38` | fix: src/App.test.tsx:47 (completeness) | equivalent: App.lazy only navigates to `/autonomics/settings`; the other two contain no body URL — the goal route never fires there, so no other mock needs the mapping |
### Findings
none
### Outside the change
none
### Done-when
- `make check` then `make check-task` green (the item that was red at `07b83415`) — met: the fix answers exactly
  that red (E1 reproduces the 2-failure mode without the mapping; with it `App.test.tsx` is 26 passed, E2);
  `make check` GREEN per the implementer's claim; `make check-task` to be re-run by the implementer after this GO,
  per the skill.
- All other items — met in rounds 1–2; `git diff 07b83415..0509763` is the one-line `App.test.tsx` fix (import +
  map entry), test-only: no wire contract, route, schema or behaviour change, no baselines, no images.
### Observations
- `App.test.tsx` is not in the brief's Scope Touch list, but the change is demanded by the Done-when gate item:
  without it `make check-task` is red and the task cannot complete, the diff is one line plus an import, the
  claim states the omission openly, and the brief's Known traps anticipated this mock trap for
  `BodyPage.test.tsx` while missing `App.test.tsx`. Read as a brief gap fixed minimally, not scope creep.
- The `?? []` fallback stays for every other path; only the goal route needed an entry.
- Commit subject `tests: answer the body goal route in the App test fetch map` matches the test-only diff.
### Not reviewed
none (diff is test-only; `make check`/`make check-task` not re-run, per skill)
