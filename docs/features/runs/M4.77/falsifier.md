# M4.77 — falsifier

## Round 1 — b90e7f26 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I changed `timeZone` to `America/Los_Angeles` and shifted `now` back one day in `W`; both failed on
line 70's range assertion (`expected false to be true`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Set `App.test.tsx:64` `timeZone` to `America/Los_Angeles`, run test | Done-when 5, fix: App.test.tsx:64 | caught: exit 1, `AssertionError` line 70 (601ms) |
| E2 | Shift `App.test.tsx:62` `now` back one day to `2026-12-08`, run test | fix: App.test.tsx:61-62 | caught: exit 1, `AssertionError` line 70 (499ms) |
| E3 | Restore `App.test.tsx`, run full parallel `npm test` in `W` | Done-when 4 | caught: exit 0, 98/98 files, 1375/1375 (23.42s, 639ms) |
| E4 | Run `App.test.tsx` verbose to time other lazy routes & post-test state | bug class: src/App.test.tsx | caught: exit 0, 27/27; target 498ms, other first lazy 309-319ms, 2nd 9-59ms |
### Findings
none
### Outside the change
none
### Done-when
- Root cause identified and documented in the report with evidence — pending: report; `FALLBACK_THROTTLE_MS = 300`
  verified at `react-dom-client.development.js:30031` and `:20311`, `lazy()` at `App.tsx:15`
- `App.test.tsx` target test fixed cleanly without hiding bugs or breaking timers — met: `git diff 7854b929..HEAD`
  adds preload + `{ timeout: 3000 }` (matches `OfflineWarmup.test.tsx:147`); `afterEach` restores timers; E1/E2 fail
- No production code changed — met: `git diff --stat 7854b929..HEAD` shows only
  `src/Autonomics/ClientApp/src/App.test.tsx` (+3/-1)
- Proven with at least 5 consecutive full parallel `npm test` runs — met: implementer recorded 5 consecutive green
  runs (1375/1375, target 752-1188ms); falsifier E3 green (1375/1375, 23.42s, target 639ms)
- Falsifier experiment: change `timeZone` or shift `now` back one day — met: E1 and E2 both failed on line 70's
  range assertion
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`
### Observations
- Strongest other reading: the other first-visited lazy route tests in `App.test.tsx` (`Settings`, `Runs`,
  `Strength`, `Wellness`, `Body`, `Hypotheses`) also wait 309-319ms unloaded behind React 19's 300ms Suspense
  fallback throttle, so they share some exposure under heavy CPU load though without test #1's cold `SummaryPage`
  transform. Out of scope for M4.77, which explicitly targets the default-range timezone test.
- In the implementer's extra earlier run at load 34.32, unrelated `WellnessView.test.tsx` hit its 5000ms timeout;
  not touched by this diff.
- `App.test.tsx:60` added comment is 171 characters on one line; fine for TS but long to read.
### Not reviewed
none
