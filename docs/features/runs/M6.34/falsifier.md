# M6.34 — falsifier

## Round 1 — eacb3ca3 (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**TASK (M6.34):** GO
T0, no verdict required; verified by inspection: the file ends with LF and commit 81b6710
touches only `docs/infra/PUBLIC-EXPORT.md`.
**TASK (M6.35):** GO
**TASK (M6.36):** GO
**TASK (M6.37):** GO
**Experiment:** Four mutations in the scratch worktree, each expected to kill exactly one test, each reverted
after. (1) M6.35: reverted `GettingStartedCard.tsx` to `todayIn(new Date(), useTimeZone())` with the original
imports, kept the HEAD test file — the rollover test alone failed (1 failed | 39 passed). (2) M6.36: removed the
`status === "notConfigured" ? "notConfigured" :` segment from the mapping — the new container case alone failed
(1 failed | 4 passed). (3) M6.37a: dropped `IsCapped(w, median)` from the outer i-loop guard of Outliers —
`CalculateShouldSkipACappedCandidateInTheOuterScanBeforeItCanPair` alone failed (442 pass, 1 fail). (4) M6.37b:
changed the recurrence comparison `<=` to `<` — `CalculateShouldApplyTheRecurrenceAtExactEquality` alone failed
(442 pass, 1 fail).

### Findings
1. none

### Done-when
- M6.35 red at Base, green after: met — experiment (1) above; green: `npx vitest run src/dashboard`
  `src/shell/DashboardPage.test.tsx` -> 40 passed in the scratch worktree.
- M6.35 `make visual` no baseline change: met — 76 passed, 20 skipped, exit 0; no PNG in the diff; `git status`
  clean after the run.
- M6.35 `make check` then `make check-task` green: not re-run here (the implementer's gate); scope clean.
- M6.36 red under the mapping mutation: met — experiment (2) above.
- M6.36 vitest green: met — `npx vitest run src/shell/DashboardPage.test.tsx` -> 5 passed; the full SPA suite
  (extra assurance) -> 1013 passed in the scratch worktree.
- M6.36 no visual baseline change: met — covered by the `make visual` run (commit 150c437 is test-only).
- M6.36 `make check` then `make check-task` green: not re-run here (the implementer's gate); scope clean.
- M6.37 two passes-at-base tests, dotnet test green: met — both carry `// passes-at-base:` reasons (lines 202,
  275); `dotnet test src/Autonomics.Analytics.Tests` -> 443 passed, 0 failed in the scratch worktree.
- M6.37 each mutation red on exactly its test: met — experiments (3) and (4) above.
- M6.37 diff lists only the test file plus workflow files: met — `git diff 2b84299..HEAD --stat` shows only
  PUBLIC-EXPORT.md, StrengthProgressionTests.cs, GettingStartedCard.tsx, DashboardPage.test.tsx; eacb3ca
  touches only the test file.
- M6.37 `make check` then `make check-task` green: not re-run here (the implementer's gate); scope clean.

### Observations
- M6.35's Done-when allows "the minute interval (and/or a focus event)"; the test fires `visibilitychange`,
  which `useToday.ts` also listens for — the brief's "and/or" reading holds.
- The rollover test asserts the exact refetched URL (`from=2016-12-03&to=2026-12-10`), matching the brief's
  "assert the request URL the mock recorded".

### Not reviewed
none (within the T1-group scope; M6.34 T0 verified by inspection only)