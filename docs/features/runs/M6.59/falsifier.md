# M6.59 — falsifier

## Round 1 — afac5d0c (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I changed `ZEBRA_ABOVE_ROWS` from 10 to 11 in `components/zebra.ts` in the scratch worktree
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.59` and ran the three zebra boundary test files; I expected the
hypotheses boundary test to go red. All three boundary tests that pin the constant went red (3 failed / 31 passed), then
the worktree was restored and its status is empty. Before the mutation, the full suite at HEAD was green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `ZEBRA_ABOVE_ROWS` 10→11; ran three zebra boundary suites in the worktree | Done-when 5 | caught: 3 red; restored |
| E2 | grep src for a local zebra const or a re-inlined `> 10` | bug class: duplicated zebra rule | caught: none remain |
### Findings
none
### Outside the change
none
### Done-when
- New `components/zebra.ts` exports `ZEBRA_ABOVE_ROWS = 10` with the one-line comment — met: the file holds the comment
  and the export; E2 shows it is the only zebra definition in src.
- All five tables import it; the local consts and the `WeeklyRollupsView` export are removed; no view imports a zebra
  constant from another feature — met: `grep -rn "ZEBRA_ABOVE" src/` lists only `zebra.ts`, the five views'
  imports/usages and the test comment; `grep -rn "ZEBRA_ABOVE_WEEKS" src/` is empty.
- The zebra boundary test passes unchanged; any test importing `ZEBRA_ABOVE_WEEKS` is updated — met: the diff to
  `HypothesesView.test.tsx` changes only the comment line; the test passes in the full run.
- `npx vitest run src/` green; `make check` green — vitest met: full run at HEAD `Tests 1175 passed (1175)`, exit 0;
  `make check` not re-run by me (heavy gate, SPA-only diff; claimed green, re-runs at the closing gate).
- Falsifier experiment (constant to 11 in a scratch worktree, boundary test red) — met: E1.
- `make check-task` green — runs after this round as the implementer's closing gate; not verifiable at round time.
### Observations
`RunGroupView.test.tsx` and `StrengthRoutineView.test.tsx` carry no zebra-boundary test (pre-existing gap; the brief
required only the hypotheses boundary test).
### Not reviewed
none