# M6.92 — falsifier

## Round 1 — e0de0567 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I put `items-end` back on `SettingsFormView.tsx:109` (then on `:120`) in the scratch worktree and
ran the settings vitest; I expected the new alignment test to go red; it did (1 failed, 99 passed at E1; 1 failed,
10 passed at E2). The restored tree is green (exit 0, 100 passed) and `make check BASE=0a111e2` is exit 0 there.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | items-end back at :109 | fix: SettingsFormView.tsx:109 | caught: test red, 1 failed 99 passed |
| E2 | items-end back at :120 | fix: SettingsFormView.tsx:120 | caught: test red, 1 failed 10 passed, exit 1 |
| E3 | grep items-end and grid in the file | Done-when 1 | caught: no items-end; :109,:120 items-start; two grids only |
| E4 | vitest, make check, e0de056 stat | Done-when 3, 4 | caught: vitest 0; check 0; e0de056 PNGs only |
| E5 | help= grep; read HrZones rows | bug class: src/settings/ | caught: no help=; uniform cells; rows aligned |
| E6 | open old vs new light/dark baselines | gate: visual baselines | caught: old misaligned, new aligned |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/settings-desktop-light.png | old: help cells sit above their row; new: rows aligned | right: aligned |
| pages.spec.ts/settings-desktop-dark.png | same defect in dark; new shot aligns every row | right: aligned |

### Outside the change
none

### Done-when
- :109/:120 items-start, no other class changes — met: diff shows only those two class tokens; grep: no items-end
- a test that fails at Base, M6.60 DOM-order test stays — met: E1/E2 red; diff only adds the new test
- vitest and make check green — met: vitest exit 0 (100 passed); make check BASE=0a111e2 exit 0 in scratch tree
- shots changed, accepted in own tests: commit, falsifier opens them — met: e0de056 PNGs only; opened old and new;
  mobile shot untouched; report PNG list pending: report
- falsifier experiment on :109 — met: E1
- make check green — met: E4
- make check-task green — pending: runs after GO

### Observations
none

### Not reviewed
make visual not re-run; baselines judged from the accepted commit's PNGs, which is what the brief asks of the
falsifier. The mobile shot is unchanged, so it carries no judgement row.