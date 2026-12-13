# M6.17 — falsifier

## Round 1 — c20ae44b (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I neutered three key lines of the fix in
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.17` and ran the suites:
(1) dropped `day >= MIN_DAY` from `isPickableDay` → 5 red (picker draft, picker blur, sheet draft,
`refuses 0202-06-01`, `refuses 1999-12-31`); (2) made `DayInput`'s `onBlur` a no-op → the blur test
red; (3) removed `useToday`'s `visibilitychange` listener → the visible-rollover test red. I also
re-ran the red-at-base proof (Base + copied new tests): 32 failed, every new test red except the
waived hidden-tab one, which passes at Base as its `// passes-at-base` waiver says. I expected each
mutation to go red on exactly the tests that pin that mechanism; it did.
### Findings
none
### Done-when
- `npx vitest run src/dateRange src/dashboard` green — met: re-ran at HEAD, 101 passed, 0 failed.
- Each new test fails at Base — met: re-ran Base + new tests, 32 failed; the only new test passing
  at Base is the waived `does not re-read the day while the tab is hidden` (comment
  `// passes-at-base: locks the visible-only refresh` present).
- `make visual` green, no baseline change — met: re-ran, exited 0, 76 passed / 20 skipped,
  `git status` shows no PNG.
- `make format`, `make check`, `make check-task` green — not re-run here (check is the
  implementer's gate after this pass); claim states GREEN.
### Observations
- `dashboard/GettingStartedCard.tsx:48` still computes `todayIn(new Date(), useTimeZone())` per
  render; outside the brief's Changes list, so not a defect, but it will not roll over at midnight
  like the picker does.
- `TrainingSnapshot.test.tsx` is outside the brief's Touch list; test-only, disclosed in the claim,
  not in Do-not-touch — acceptable.
- The implementer's H10–H12 hunks (`const today = useToday()` in RangePicker/RangeSheet/
  TrainingSnapshot) are behaviorally indistinguishable from `todayIn(new Date(), …)` because
  `useDateRange` re-renders at the same instant; kept per the brief's Changes 5/6/7 (single-sourcing
  `today`) — reasonable.
- The Amendment requires the report to say a real-browser check of typing a 4-digit year is not
  covered by the tests; the run dir has no report yet — make sure it lands with that sentence.
### Not reviewed
`make format`/`make check` (skill: not redone); the full SPA suite beyond `src/dateRange` +
`src/dashboard` (claim: 994 passed after f76901d; c20ae44 only adds the dashboard test already in
the 101).