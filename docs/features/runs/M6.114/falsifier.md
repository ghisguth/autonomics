# M6.114 — falsifier

## Round 1 — da0bad27 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverted `SettingsPage.tsx` in the scratch worktree back to `useDateRange` and
`queryKeys.bodyGoal(to)` and ran `npx vitest run src/settings/SettingsPage.test.tsx`; I expected the second-date
invalidation, observed-refetch, and prefix-spy tests to fail; 3 failed and 54 passed (`otherDate` not invalidated,
`bodyGoalGets()` returned `[]`, and `invalidateQueries` received `["body", "goal", "2026-12-17"]`).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted `SettingsPage.tsx` in scratch worktree to `useDateRange` + `queryKeys.bodyGoal(to)` and ran `npx vitest run src/settings/SettingsPage.test.tsx` | Done-when 1-4, fix: SettingsPage.tsx:43 | caught: 3 failed / 54 passed (`otherDate` `isInvalidated` false, observed refetch `[]`, spy received `["body", "goal", "2026-12-17"]`) |
| E2 | Checked sibling `REPROCESS_INTEGRITY_PROBLEM` path (`SettingsPage.tsx:53-54` -> `integrity.ts:26`) and ran `git grep -n 'bodyGoals\|bodyGoal(' -- src/Autonomics/ClientApp/src` plus `npx vitest run src/settings/integrity.test.ts` | bug class: SettingsPage.tsx:53-54 | caught: `integrity.ts:26` already uses `queryKeys.bodyGoals()`, `integrity.test.ts` 2 passed, and no other production caller invalidates `bodyGoal(date)` |
### Findings
none
### Outside the change
none
### Done-when
- `SettingsPage.tsx` invalidates `queryKeys.bodyGoals()` on save success and drops `useDateRange` and
  `const { to } = useDateRange();` — met: `git diff e851edfa..da0bad27 -- SettingsPage.tsx` and E1.
- Red-first test in `SettingsPage.test.tsx` covers a second date invalidated and refetched when observed — met:
  E1 failed 3/57 when reverted and `npx vitest run src/settings/SettingsPage.test.tsx` passed 57/57 at `da0bad27`.
- `SettingsPage.test.tsx` asserts `invalidateQueries` receives `{ queryKey: queryKeys.bodyGoals() }` — met:
  verified at `SettingsPage.test.tsx:229` and E1.
- Falsifier experiment reverting `SettingsPage.tsx` to `queryKeys.bodyGoal(to)` fails the second-date tests and
  prefix assertion — met: E1 (3 failed, 54 passed).
- `npx vitest run src/settings/SettingsPage.test.tsx` and `make check` green — met: `57 passed (57)` and
  `check: GREEN`.
- `make visual` has no shot changes and report states runtime and "none" — pending: the report (no baseline PNGs
  changed in `git diff --stat`; implementer reported 86 passed, 26 skipped in 31.3s).
- `make check` then `make check-task` green on main after landing — pending: `make check-task` after landing.
### Observations
none
### Not reviewed
none
