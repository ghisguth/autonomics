# M1.49 — falsifier

## Round 1 — 17c9d5a2 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `/private/tmp/autonomics/Autonomics/worktrees/falsify-M1.49`, I added `shortSleep` to `evaluable`
in `ReadinessThrottle.cs` (violating non-voting `minimumSignals`); I expected
`ShortSleepAloneShouldStayUnknownAndNeverCountTowardMinimumSignals` to fail; it failed with
`day.Condition should be ThrottleCondition.Unknown but was ThrottleCondition.Green` (exit 2). I also mutated
`ReadinessThrottle.cs` so `shortSleep.Verdict == ThrottleVerdict.Fired` forced `ThrottleCondition.Red`; I expected
`ShortSleepShouldFireOnAShortNightAndGateIntervalsOnGreenDays` to fail; it failed with
`day.Condition should be ThrottleCondition.Green but was ThrottleCondition.Red` (exit 2). Both mutations were reverted
cleanly.

### Findings
none

### Done-when
- `ReadinessThrottleTests` (all 9 cases + Dec 6-10 worked example) — met:
  `dotnet test --project src/Autonomics.Analytics.Tests` passed 391/391; verified all 9 cases and exact seconds (27972,
  13860, 15192, 19872, 22428) in the diff.
- `SettingsComponentTests` (defaults, stored row, 4 invalid bounds, 4 valid bounds, pre-change 11-key JSON test) —
  met: targeted `Autonomics.ComponentTests` passed 102/102; diff verified.
- `ThrottleComponentTests` (`SleepS` 17000 s test + existing `noData` assertion) — met: included in 102/102 passing
  component tests; diff verified.
- `WireContractTests` & `wireContract.test.ts` — met: `dotnet test --project src/Autonomics.Tests` passed 161/161;
  `npx vitest run` passed 53 files / 548 tests (including `wireContract.test.ts` 54/54).
- Vitest (`ThrottleCardView.test.tsx`, `ThrottleStripView.test.tsx`, `SettingsPage.test.tsx`, invented fixtures) —
  met: all 548 vitest tests passed; assertions verified against brief.
- `MarkdownReportTests` & `ExportMarkdown.md` golden — met: `Autonomics.Tests` 161/161 and `ExportComponentTests`
  included in 102/102; golden shows `**Short sleep:**` line and left-aligned `Short sleep` column.
- Docs (`ANALYTICS.md` §8, `API.md`, `PROJECT.md`) — met: all required rules, directives, backtest numbers, DTO fields
  and validation bounds verified in diff.
- Local deployment backtest (for `docs/features/reports/M1.49.md` written after `make check-task`) — met: read-only
  GET against `https://localhost/autonomics/api/throttle/history?from=2025-12-01&to=2026-11-18` returned 353 days
  (265 Green, 88 Red), `shortSleep` fired 97 (67 Green, 30 Red), clear 249, noData 7 (6 partial); `2026-10-09` Green
  with new directive (`12000`, `2`), `2026-11-13` Red with Red directive (`11280`, `2`).
- `git diff --stat 2986cc6..HEAD -- tools/ db/` empty; scope exact (27 files, all in Scope) — met.

### Observations
none

### Not reviewed
`make check-task` and the post-gate report `docs/features/reports/M1.49.md` (run/written by the implementer after GO).
