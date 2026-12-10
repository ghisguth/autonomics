# M1.50 — falsifier

## Round 1 — b106cc15 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In my worktree I ran three mutations, one at a time, each against StrengthRoutineView.test.tsx.
(1) I dropped `sticky` from the Exercise header, which is the BASE source. I expected the new test to go red, and it
failed at line 48 (`toHaveClass("sticky left-0 bg-surface")`, received without `sticky`). (2) I added `sticky` to the
Δ kg header. It failed at line 50. (3) I added `sticky` to the Δ kg `<td>` in DeltaCell. It failed too. With the
mutations reverted, `npx vitest run src/strength` gives 3 files and 20 tests passed.
### Findings
none
### Done-when
- Red test at BASE: Exercise header has `sticky`, `left-0`, `bg-surface` — met. Mutation (1) is the BASE source and
  it goes red. `bg-surface` comes from the shared `th` constant and is asserted on the header and on the row header.
- Δ kg header and cells non-sticky, asserted — met. Mutations (2) and (3) each go red. The cell assertion checks only
  the first exercise row, which is enough because every row renders DeltaCell the same way.
- Optional rendered check at 375x812 — not done (optional, claimed as such).
- `make check` — not re-run by me (the claim says GREEN).
  `make check-task`, report and end-task come after this round.
- Scope — `git diff --stat 90f6c14d` touches only the two files the brief allows. 1 line of production code changed.
### Observations
The test uses `headers[0]`/`headers[1]` by position rather than by name. It is fine for this fixed column order.
### Not reviewed
The rendered sticky behaviour in a real browser. jsdom only checks class names, not layout or z-order over the
`even:bg-surface-muted` rows.
