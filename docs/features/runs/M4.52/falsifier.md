# M4.52 — falsifier

## Round 1 — 39acc950 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverted each handler of the fix in the scratch worktree and ran the strip tests; I expected each
revert to turn its paired test red. E1 and E3 did. E2 survived: the save error renders only under a selected day,
"Back to today" deselects, and every re-select resets via selectDay, so that one reset() is unobservable.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | onSelectDay back to setSelectedDate | fix: ThrottleStrip.tsx:52 | caught: test 1 red, 1 of 13 failed |
| E2 | Back-to-today handler reverted alone | fix: ThrottleStrip.tsx:57 | equivalent: unobservable while deselected |
| E3 | drop the isError guard, reset always | fix: ThrottleStrip.tsx:28 | caught: test 3 red, 1 of 13 failed |
| E4 | whole fix reverted to Base | bug class: stale-error paths via selectDay | caught: tests 1-2 red, 3 green |

### Findings
none

### Outside the change
none

### Done-when
- Code shape — met: selectDay matches the brief snippet verbatim, directly after the useState line; onSelectDay and
  "Back to today" call it; the diff shows no other production change.
- Red first, three cases — met: the three tests match the brief's prescribed steps; E4 shows tests 1 and 2 red and
  test 3 green without the fix, matching the claim's red-at-BASE output (2 failed, 11 passed).
- Falsifier experiments — met for (1) and (3), both caught; (2) is equivalent, E2: the brief's "test 2 goes red"
  cannot be produced because the Back-to-today reset changes no observable behaviour. The bug is still caught by
  E1 (cell path) and E4 (whole-fix revert).
- SPA brief — met: the diff touches no baseline PNG; grep 'Tag not saved' in visual specs exits 1 (no match);
  the claim ran make visual green, 86 passed, exit 0.
- make check / make check-task — the claim reports make check GREEN; check-task is the implementer's step 7 after
  this pass, so it was not run here.

### Observations
- Brief experiment (2) expects "test 2 goes red" when only the Back-to-today handler is reverted, but that reset()
  is behaviourally redundant: the alert renders only for a selected day, deselecting hides it, and any later
  selection resets via selectDay. Informational only; no action required.

### Not reviewed
- make visual not re-run in full; relied on the diff stat, the grep, and the claim's green run.
- make check and make check-task not run here (claim reports check green; check-task is step 7).
