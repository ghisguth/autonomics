# M4.53 — falsifier

## Round 1 — 8b3cbe1f (first pass)
**CODE:** n/a (T0 docs + T1 fix group)
**Class:** -
**TASK (M4.53):** GO
**TASK (M4.54):** GO
**Experiment:** I mutated the shared `ZEBRA_ABOVE_WEEKS` in `src/Autonomics/ClientApp/src/summary/WeeklyRollupsView.tsx`
from 10 to 11 in my scratch worktree; I expected the existing summary zebra boundary test to go red if the constant is
the single source of truth; `zebra-stripes only a table of more than ten weeks` failed (1 failed | 52 passed), so the
summary threshold moved with the constant and the hypotheses comparison at `HypothesesView.tsx:36` reads the same one
definition; restored, worktree clean. The bug-class probe grepped both changed files for other inline `> N`
thresholds: only `< 7` (days in a week) and `> 0` (swim present) remain — no other literal rule.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Constant →11 in `summary/WeeklyRollupsView.tsx`; ran vitest | Done-when M4.54 item 4 | caught: zebra test red |
| E2 | Counted `pages` in `visual/pages.spec.ts` | Done-when M4.53 item 1 | caught: eight routes; doc says eight |
| E3 | Searched eslint config for a restricted-paths rule | Done-when M4.54 item 2 | caught: no rule; spa-lint GREEN |
| E4 | Grepped changed files for other inline `> N` | bug class: inlined zebra threshold | caught: `< 7` and `> 0` only |

### Findings
none

### Outside the change
none

### Done-when
- M4.53: both mentions say eight routes — met: `grep -n "eight routes\|8 routes" docs/features/visual-testing.md` gives
  `:25` "the eight routes and the non-default Wellness and Body families" and `:42` "the 8 routes (4 projects),
  Wellness and Body families (light)".
- M4.53: diff touches no code/harness/config — met: `git diff --name-only 5b644b5..0cd147f` lists only
  `docs/features/visual-testing.md`.
- M4.53: wrap + `make check` — met: `tools/check.py wrap` prints "0 lines wrapped", check GREEN; `make check` GREEN.
- M4.54: exports `ZEBRA_ABOVE_WEEKS`, own use unchanged — met: `WeeklyRollupsView.tsx:9` export, `:77` unchanged.
- M4.54: hypotheses imports and renders the named comparison; literal gone — met: `HypothesesView.tsx:7` import,
  `:36` `zebra={data.tests.length > ZEBRA_ABOVE_WEEKS}`; `grep -n "> 10"` in that file exits 1.
- M4.54: `npx vitest run src/hypotheses/ src/summary/` green — met: re-ran in the scratch worktree, 9 files,
  53 tests passed.
- M4.54: shared-constant mutation experiment — met: E1 above.
- `make check-task` — pending, implementer step 7 after this round (both claims say so).

### Observations
none

### Not reviewed
`make check-task` and `make visual` (quick gate does not run them; step 7 after this round).

## Round 2 — c47dbf75 (re-check of round 1)
**CODE:** n/a (T1 group)
**Class:** -
**TASK (M4.53):** GO
**TASK (M4.54):** GO
**Experiment:** I mutated the shared `ZEBRA_ABOVE_WEEKS` in `WeeklyRollupsView.tsx:9` to 11, then to 9, in my
scratch worktree and re-ran `npx vitest run src/hypotheses/ src/summary/`; I expected the new hypotheses zebra
test to react to round 1's mutation; it went red both ways (2 failed | 52 passed each way), and the same test
passes against BASE production code, so its `passes-at-base` marker is honest.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Constant 10→11 in `summary/WeeklyRollupsView.tsx:9`; vitest src/hypotheses/ src/summary/ | Done-when M4.54 item 4 (round 1 E1 re-run) + new test's reaction | caught: 2 failed — both `zebra-stripes only a table of more than ten …` tests red |
| E2 | Constant 10→9; same run | bug class: shared-constant drift (downward) | caught: 2 failed — new test red on the 10-test leg (stripes where it must not) |
| E3 | Checked out `5b644b5f`, copied the new test in, ran vitest src/hypotheses/ | Done-when M4.54 item 3 (passes-at-base marker) | caught: 15 passed, exit 0 against the inline `> 10` render |
| E4 | `git diff --stat 5b644b5f..c47dbf75` | Done-when M4.53 item 2 (scope of the diff) | caught: 4 files — doc (M4.53), two prod files (M4.54), one additive test (gate-driven) |

### Findings
none

### Outside the change
none

### Done-when
- M4.53: every item — unchanged since round 1 (`git diff 8b3cbe1f..c47dbf75` touches only the test file, not
  `docs/features/visual-testing.md`); round 1's GO stands.
- M4.54: `npx vitest run src/hypotheses/ src/summary/` green — met: re-run in the scratch worktree at c47dbf75,
  9 files, 54 tests passed, exit 0 (matches the claim).
- M4.54: falsifier mutation experiment — met: E1/E2 above; mutation named (`ZEBRA_ABOVE_WEEKS` 10→11 and →9) and file
  (`src/Autonomics/ClientApp/src/summary/WeeklyRollupsView.tsx`).
- `make check-task` — pending, implementer step 7 after this round (claim says so; round 1 recorded the same).

### Observations
- The M4.54 brief's "Do not touch: tests" collides with the check-task `tests-changed` gate ("code changed and no test
  did", fact per Main): without a test change Done-when item 5 is unreachable. The added no-regression test is the
  minimal reconciliation — additive only, no existing test altered, passes at BASE (E3). Strongest other reading
  (test commit is out of scope → NO-GO) would make the brief's own Done-when unsatisfiable.
- The second commit (c47dbf75) is the blank-line cosmetic only, as claimed; no production code changed since 8b3cbe1f.

### Not reviewed
`make check-task` and `make visual` (step 7 after this round).
