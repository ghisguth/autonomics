# M6.101 — falsifier

## Round 1 — 8b2b1592 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I set CoefficientDecimals 5 -> 3 in the scratch worktree; 3 of 4 goldens went red, restore green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | swap CoefficientDecimals 5->3, run the suite | fix: HypothesesController.cs:22 | caught: 3/4 red, both mappers |
| E2 | PearsonR rounded with RSquaredDecimals | bug class: wrong-field wiring | caught: r 0.122 -> 0.1222, 2/4 red |
| E3 | corrupt the null-case message, run the theory | Done-when 2 | caught: the null case fails alone |
| E4 | run the strengthened null case at BASE | Done-when 2 | caught: 4/4 green, the label is right |
### Findings
none
### Outside the change
none
### Done-when
- Mappers replace the tuple, named constants 3/5/5/3/4 — met: grep MapFit empty; HypothesesControllerTests 4/4
- Null case asserts key and message — met: E3 proves it live; E4 green at BASE, label right
- Falsifier precision swap turns a golden red — met: E1, 3 of 4 red
- Both test commands and make check green — met: 4/4, 106/106, make check GREEN
- make check then make check-task green — pending: make check-task runs after the GO
### Observations
none
### Not reviewed
none