# M1.47 — falsifier

## Round 1 — 97b46d2e (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In my worktree `falsify-M1.47` I mutated `BodyPage.tsx:27` four ways and ran
`npx vitest run src/body/BodyPage.test.tsx` each time; I expected exactly one new test red per mutation. (A) `.at(-1)`
-> `.at(0)`: only "names the newest of several older readings" red (Nov 10 text not found). (D) kind filter ->
`filter(() => true)`: only "points an empty tape tab at the last tape reading, not a later scale one" red (Oct 20
text not found). (E, mine) `findLast` hardcoded to `kind === "scale"`: the tape test red. (F, mine) sort ascending by
date then `.at(0)`: the newest-of-several test red. Unmutated: 8 passed. All mutations reverted (`git status` clean).
### Findings
none
### Done-when
- Mutation A: test 1 fails — met: reproduced, 1 failed / 7 passed, the failing test is test 1.
- Mutation D: test 2 fails — met: reproduced, 1 failed / 7 passed, the failing test is test 2.
- Mutations reverted, diff touches only the test file — met: `git diff d9d5974c --name-only` in the lane lists only
  `src/Autonomics/ClientApp/src/body/BodyPage.test.tsx`; lane tree clean.
- `make check` then `make check-task` green — `make check` claimed GREEN (not re-run); `make check-task` runs after
  the stamp, by the implementer.
### Observations
Fixtures stay ascending (as the API answers) and use invented dates; both tests carry `// passes-at-base:` markers and
assert the Show it from/to range as the brief asks (2026-10-12/2026-11-10 and 2026-09-21/2026-10-20).
### Not reviewed
none
