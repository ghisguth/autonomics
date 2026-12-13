# M6.16 — falsifier

## Round 1 — b71a8133 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverted the fix's one behavioural line (dropped `|| cell.reps === 0` from `repsPerSet`) in a
scratch worktree at b71a8133 and ran `npx vitest run src/strength/StrengthRoutineView.test.tsx`; I expected the new
case to fail on `26.0 ×0` and `BW ×0`; it did — `Tests 1 failed | 18 passed (19)`, exit 1, with
`expected [ '+4.7 kg', '26.0 ×0', 'BW ×0', …(1) ] to deeply equal [ '+4.7 kg', '26.0', 'BW', '40.0 ×10' ]`. After
`git restore`, the same file is green at b71a8133 (19/19, exit 0). `npm test` at main — whose SPA code is identical
to b71a8133, `b71a8133..main` adding only the docs briefs M6.29 and M5.21 — is `Test Files 72 passed (72)`,
`Tests 959 passed (959)`, exit 0. `make visual` at main: exit 0, `72 passed (22.2s)`, `20 skipped`, and the main
checkout is clean afterwards (no baseline changed). `npm run prettify && npm run lint:fix` in the scratch worktree
leave it clean, so the commit is format-clean. `tools/check.py quick --base 59275684` in the b71a8133 worktree:
`check: GREEN`, exit 0. `git diff 59275684 b71a8133 --stat` shows only the two Scope files (14 insertions, 2
deletions): no PNG, no C#, no wireContract.json; `cellTitle`, `plural` and `MatrixCell` are untouched, so the hover
title still reports `1 set · 0 reps` / `2 sets · 0 reps`.

### Findings
none — no defect found in the diff, the new test, or the Done-when evidence.

### Done-when
- new vitest case passes and fails on Base — met: green 19/19 (exit 0) at b71a8133 in the scratch worktree; my
  revert of the fix line turns the new case red with `26.0 ×0` / `BW ×0` (`Tests 1 failed | 18 passed (19)`, exit 1),
  the same failure the claim records on Base.
- all other cases still pass (`make test-client`) — met: `npm test` at main (SPA code identical to b71a8133):
  `Test Files 72 passed (72)`, `Tests 959 passed (959)`, exit 0.
- `make visual` green with no baseline change — met: exit 0, `72 passed (22.2s)`, `20 skipped`; the main checkout is
  clean afterwards, no baseline PNG changed.
- `make format`, then `make check`, then `make check-task` green — format met (prettify + lint:fix are a no-op on
  the commit, the worktree stays clean); check met (`check.py quick --base 59275684` in the b71a8133 worktree:
  `check: GREEN`, exit 0); `make check-task` is the implementer's post-stamp step and is correctly not yet run.

### Observations
- A full `npm test` in a scratch worktree with `node_modules` symlinked to the main checkout fails ~235 tests for
  environmental reasons (react-dom `useEffect` null — dual React instances); the repo's own `visual/run.sh` notes
  the same symlink pattern. Full-suite runs belong at the checkout itself; a worktree failure is not a finding.
- main moved twice during the round with docs-only commits (the M6.29 and M5.21 briefs); the round names the patch
  under review, b71a8133, whose parent is the task BASE 59275684.

### Not reviewed
- `make check-task` (post-stamp by design; forbidden to the falsifier) and the local API data behind the brief's
  "falsified if" clause (the architect verified it; the new test pins the rendering rule).
