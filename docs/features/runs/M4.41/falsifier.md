# M4.41 — falsifier

## Round 1 — db15490e (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I neutered `deleteHrZoneProfile` (dropped the `toApiError` throw, then routed the 204
through `readJson`), broke the confirm toggle (direct `onConfirmDelete`, swapping `key`), dropped the
404 invalidation, dropped the activity invalidation on delete success, dropped `|| deleting !== null`
on submit, deleted the focus `useEffect`, and removed `setConfirmingDelete(null)` from `submit`;
I expected each to turn its named test red; all nine did, and every run was reverted
(`git status --porcelain` empty after each).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `client.ts`: `toApiError` throw → plain `Error` | Done-when 1 (500 → ApiError) | caught: integrity test red |
| E2 | `client.ts`: `readJson<void>` on the 204 path (exp 7) | Done-when 1 (204, no readJson) | caught: 204 test red |
| E3 | view toggle calls `onConfirmDelete` always (exp 1) | Done-when 2/3 (confirm) | caught: 8 tests red (view + page a) |
| E4 | view toggle `key` swaps with `confirming` (exp 2) | Done-when 3 (focus on toggle) | caught: page (a) and (b) red |
| E5 | submit `disabled={saving}` (drop delete guard, exp 5) | Done-when 2/3 (busy) | caught: view disabled test red |
| E6 | view: focus `useEffect` deleted (exp 6) | Done-when 2/3 (notice focused) | caught: view focus + page (a) red |
| E7 | container 404: drop hr-zones invalidation (exp 3) | Done-when 3 (404 drops row) | caught: page (d) red |
| E8 | container success: hr-zones-only invalidation (exp 4) | Done-when 3 (activities refresh) | caught: page (a) red |
| E9 | `submit`: drop `setConfirmingDelete(null)` (Amend 1) | Done-when 3 (g) | caught: test (g) red |
### Findings
none
### Outside the change
none
### Done-when
- client.test.ts delete tests — met: E1/E2 turn them red for the right reason; 29 passed at HEAD.
- HrZonesSectionView.test.tsx — met: 12 green at HEAD; E3/E5/E6 turn the relevant ones red.
- SettingsPage.test.tsx (a)-(g) — met: 47 green at HEAD; E3/E4/E7/E8/E9 turn (a),(b),(d),(g) red.
- `npx vitest run src/settings src/api` and `make test-client` — met: 183 and 1042 passed,
  re-run by me in the falsifier worktree at db15490e.
- Falsifier experiments (1)-(7) — met: all seven ran (E2-E6, E7, E8, E3), each turned its named test red.
- `make visual` green, own tests: commit — met: 76 passed re-run by me; baselines are commit db15490,
  only `settings-desktop-{light,dark}.png` changed, both named in the claim with the brief's expected
  reason; mobile unchanged (brief allows either); no image added outside baselines.
- `make check` then `make check-task` — not run by the falsifier (check-task forbidden here); claim
  reports green, `make end-task` re-runs it after the GO.
### Observations
- The BASE..HEAD range also carries `fb6ac68` (docs: model effort report / B010-B011 comparison),
  outside the brief's Scope; a separate process-docs task. M4.41's own commits (c8c08c9, 077df44,
  db15490) match the commit plan exactly. No code impact.
- E1 (dropping `toApiError`) is beyond the brief's seven experiments and adds error-path coverage.
### Not reviewed
- Red-at-Base outputs: taken from the claim; the mutation experiments pin every new test to the
  change's behaviour, stronger evidence than the red-first run.
- `make check-task` and the report's baseline reconciliation (`make end-task`): after this GO.
