# M6.97 — falsifier

## Round 1 — c18a92b9 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated the three drawer/toggle lines and pixel-diffed the two shots the brief called identical.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `:39` gate `(run\|\|swim)`→`(run)` | Done-when 1, fix :39 | caught: swim red, no Distance |
| E2 | `:40` dur after Elev + `:53` shared unconditional | Done-when 1, fix :40,:53 | caught: run-order red, wrong seq |
| E3 | `HypothesesView:141` actionLink→dateButton | fix HypothesesView:141 | caught: toggle red, no text-muted |
| E4 | magick diff BASE/HEAD activity-strength | gate activity-strength-* | caught: bg matrix moved, drawer same |
| E5 | `:54` shared gate also drops swim | bug class ActivityDrawerView:54 | caught: swim red, no Duration |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| runs-desktop-light.png | Date text on cell left edge, level with Date header | right: alignment fix |
| runs-{desktop-dark,mobile-light,mobile-dark}.png | Same table, theme/viewport only | right: mirrors light |
| strength-desktop-light.png | Right-aligned matrix dates over numbers | right: alignment fix |
| strength-{desktop-dark,mobile-light,mobile-dark}.png | Same page, theme/viewport only | right: mirrors light |
| hypotheses-desktop-light.png | H4 toggle plain link, no underline, 8px left | right: toggle restyle |
| hypotheses-{desktop-dark,mobile-*}.png | Same table, theme/viewport only | right: mirrors light |
| activity-run-desktop-light.png | Drawer Distance,Duration,Avg pace,Elevation | right: run order |
| activity-run-mobile-light.png | Same drawer, mobile width | right: mirrors desktop |
| activity-strength-desktop-light.png | Drawer no Distance; only bg behind scrim moved | right: rows unchanged |
| activity-strength-mobile-light.png | Same, mobile width | right: mirrors desktop |

### Outside the change
none

### Done-when
- Swim Distance + run order + vitest — met: vitest ActivityDrawerView 11 passed; E1/E2 guard it.
- Test fails on Base — met: swim/run-order red under E1/E2, green on HEAD; no passes-at-base.
- Scratch-worktree experiment — met: E1/E2/E5 in worktrees/falsify-M6.97.
- make visual + counts — met: 12/2/86; 16 PNGs in c18a92b, 70 untouched; make visual not re-run.
- make check + check-task — pending: check claimed green; check-task after land.

### Observations
none

### Not reviewed
Dark/mobile variants judged as mirrors of light-desktop (same DOM). make visual/check not re-run.

## Round 2 — c18a92b9 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I opened all 16 shots beside BASE; expected the 8 px shift and drawer order; both present.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `:39` gate `(run\|\|swim)`->`(run)`, swim test (round 1; HEAD unchanged) | Done-when 1, fix: src/Autonomics/ClientApp/src/activity/ActivityDrawerView.tsx:39 | caught: swim red, no Distance |
| E2 | `:40` dur after Elev + `:53` shared unconditional (round 1) | Done-when 1, fix: src/Autonomics/ClientApp/src/activity/ActivityDrawerView.tsx:40,53 | caught: run-order red, wrong seq |
| E3 | `HypothesesView:141` actionLink->dateButton (round 1) | fix: src/Autonomics/ClientApp/src/hypotheses/HypothesesView.tsx:141 | caught: toggle red, no text-muted |
| E4 | magick diff BASE/HEAD activity-strength (round 1) | gate: interactions.spec.ts/activity-strength-desktop-light.png | caught: bg matrix moved, drawer same |
| E5 | `:54` shared gate also drops swim (round 1) | bug class: src/Autonomics/ClientApp/src/activity/ActivityDrawerView.tsx:54 | caught: swim red, no Duration |
| E6 | trim-bbox of matrix header strip, BASE vs HEAD, four strength shots | gate: pages.spec.ts/strength-desktop-light.png | caught: header dates +8 px (+9->+17 desktop, +1->+9 mobile), numbers unmoved |
| E7 | opened all 16 changed shots beside BASE at full res | gate: interactions.spec.ts/activity-run-desktop-light.png | caught: HEAD drawer Distance, Duration, Avg pace, Elevation; BASE had Duration after Elevation |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/runs-desktop-light.png | BASE: date text 8 px right of the left-aligned Date header and cell edge; HEAD: date on the header edge, zebra and columns otherwise unchanged | right: 8 px drift gone |
| pages.spec.ts/runs-desktop-dark.png | Same table, dark theme; diff bbox identical to the light shot | right: mirrors light |
| pages.spec.ts/runs-mobile-light.png | BASE: "Nov 17" sits ~8 px right of the "Date" header; HEAD aligned on it | right: mirrors desktop |
| pages.spec.ts/runs-mobile-dark.png | Same table, dark, mobile width | right: mirrors light |
| pages.spec.ts/strength-desktop-light.png | BASE: right-aligned matrix header dates 8 px left of the numbers below; HEAD: dates on the numbers edge, numbers unmoved | right: alignment fix |
| pages.spec.ts/strength-desktop-dark.png | Same matrix, dark; header strip trim moved +9->+17 | right: mirrors light |
| pages.spec.ts/strength-mobile-light.png | BASE: first matrix column header date 8 px off its numbers; HEAD pulled onto them | right: same 8 px pull-back |
| pages.spec.ts/strength-mobile-dark.png | Same matrix column, dark | right: mirrors light |
| pages.spec.ts/hypotheses-desktop-light.png | BASE: H4 toggle underlined and indented 8 px; HEAD: plain actionLink, rows shift down 12 px for the 44 px toggle | right: toggle restyle per brief decision 2 |
| pages.spec.ts/hypotheses-desktop-dark.png | Same toggle, dark | right: mirrors light |
| pages.spec.ts/hypotheses-mobile-light.png | BASE: underlined indented toggle; HEAD: plain link at the cell edge | right: mirrors desktop |
| pages.spec.ts/hypotheses-mobile-dark.png | Same toggle row, dark | right: mirrors light |
| interactions.spec.ts/activity-run-desktop-light.png | BASE drawer: Distance, Avg pace, Elevation, Duration; HEAD: Distance, Duration, Avg pace, Elevation; zone table identical | right: run order fixed |
| interactions.spec.ts/activity-run-mobile-light.png | Same drawer rows on the mobile sheet, Duration above Avg pace in HEAD | right: mirrors desktop |
| interactions.spec.ts/activity-strength-desktop-light.png | Drawer set rows identical in both; only the matrix dates behind the scrim moved +8 px | right: drawer rows unchanged as the brief requires |
| interactions.spec.ts/activity-strength-mobile-light.png | Single matrix date row "11-13" shifted +8 px, underline kept | right: mirrors desktop |
### Outside the change
none
### Done-when
- Swim Distance + run order + vitest — met: vitest ActivityDrawerView 11 passed (round 1); E1/E2 guard it.
- Test fails on Base — met: swim/run-order red under E1/E2, green on HEAD; no passes-at-base.
- Scratch-worktree experiment — met: E1/E2/E5 in worktrees/falsify-M6.97.
- make visual + counts — met: 12/2/86; 16 PNGs in c18a92b, 70 untouched; make visual not re-run.
- make check + check-task — pending: check claimed green; check-task after land.
### Observations
none
### Not reviewed
Mutations not re-run (HEAD unchanged; E1-E5 carry round-1 results). make visual/check-task not re-run.