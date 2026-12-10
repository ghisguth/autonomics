# M1.46 — falsifier

## Round 1 — f6bf4913 (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I did three mutations in falsify-M1.46: (a) put `max-w-56` back on the SyncNowButton status `p`
next to the new `sm:` classes, (b) added `border` to the `good` StatusChip tone, (c) neutered `ownValue` to
`return map[key]`. I expected all three to go red; (c) went red (4 prototype-key cases fail), but (a) and (b)
passed: 16/16 green in SyncNowButton.test.tsx and StatusChip.test.tsx.
### Findings
1. The negative class assertions cannot fail on a single leftover class. jest-dom
   `not.toHaveClass("max-w-56", "truncate")` and `not.toHaveClass("border", "border-hairline")` fail only when the
   element has ALL listed classes, so a phone message still capped by `max-w-56` (or still `truncate`) and a
   good/caution/bad chip with `border` pass. — mutation (a)/(b) above, then
   `npx vitest run src/shell/SyncNowButton.test.tsx src/components/StatusChip.test.tsx` → 16 passed — smallest fix:
   one assertion per class: `expect(status).not.toHaveClass("max-w-56"); expect(status).not.toHaveClass("truncate");`
   in SyncNowButton.test.tsx and FitIndexUpload.test.tsx, and `not.toHaveClass("border")` for good/caution/bad in
   StatusChip.test.tsx (test-only commit; production code is right).
### Done-when
- Shell class tests (sm:max-w-56, sm:truncate, not max-w-56 / truncate) — NOT met: the "not max-w-56 / truncate"
  half is not proven (Finding 1); the positive half is fine.
- labels.test.ts prototype keys — met: neutering `ownValue` turns 4 cases red; existing cases unchanged.
- StatusChip neutral border, good/caution/bad no `border` — NOT met: "no `border`" is not proven (Finding 1).
- time.test.ts far-future case — met: present, green; clamp is dead code as the brief says.
- vitest green — met: `npx vitest run` at f6bf4913 → 53 files, 536 passed. make check not re-run (claimed GREEN).
### Observations
Production diff matches the brief and Scope (9 files, nothing outside). `hrvStatusLabel` uses
`ownValue(...) !== undefined`, fine since no tone is undefined.
### Not reviewed
Red-on-base of commit 1 not re-run (claimed 7 failures); make check not re-run.

## Round 2 — 70e53669 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the round-1 mutations against the split assertions and added two more:
(a) `max-w-56` back on the SyncNowButton status, (b) `truncate` back on the FitIndexUpload status, (c) `border` on the
good tone, (d) `border-hairline` on the bad tone. I expected each to go red; each did:
`npx vitest run src/shell src/components` → 1 failed | 164 passed for every mutation, and 165 passed on the unmutated
HEAD.
### Findings
none
### Done-when
- Shell class tests (sm:max-w-56, sm:truncate, not max-w-56, not truncate) — met: mutations (a) and (b) go red.
- labels.test.ts prototype keys — met (round 1: neutering `ownValue` → 4 red).
- StatusChip neutral border; good/caution/bad have no `border` — met: mutations (c) and (d) go red.
- time.test.ts far-future case — met (round 1).
- vitest green — met: shell + components 165 passed at 70e53669; round 1 had the full suite at 536 passed.
  make check / check-task are run by the implementer.
### Observations
The fix commit 70e53669 changes only tests: 3 test files, +6/-3, nothing outside Scope.
### Not reviewed
I did not re-run the full vitest suite at 70e53669; the change is test-only in 3 files that were re-run.
