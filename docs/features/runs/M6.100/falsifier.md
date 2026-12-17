# M6.100 — falsifier

## Round 1 — 3cd73208 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** Each fix half reverted alone reddened exactly its guarding test; the full revert gave the claimed red.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | key hard-coded back at SettingsPage.tsx:45; ran SettingsPage.test | done-when 1 | caught: spy test red 1/56 |
| E2 | label back inside formatRate at GoalCard.tsx:36 | done-when 2 | caught: null-rate red 1/13 |
| E3 | band separator inside span at GoalCard.tsx:64 | fix: GoalCard.tsx:64 | caught: separator-head red 3/13 |
| E4 | GoalCard.tsx:67 separator made unconditional | fix: GoalCard.tsx:67 | caught: null-rate red 1/13 |
| E5 | ETA span unconditional at GoalCard.tsx:69 | fix: GoalCard.tsx:69 | caught: says-inside-band red 2/13 |
| E6 | both src files reverted to BASE shape | done-when 1, 2 | caught: 5 failed / 64 passed |
| E7 | clean HEAD: vitest src/body + src/settings | done-when 4 | caught: 171 passed (171) |
| E8 | make check in the lane | done-when 4 | caught: check: GREEN |
| E9 | pixel-compare 4 changed baselines vs BASE | done-when 5 | caught: sep trails; mobile line 2 starts trend |
| E10 | grepped body-goal invalidate/fetch sites | bug class: cache-key mismatch | caught: key identical both sides |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| body-desktop-light.png | separators trail clause; labels level with values | right: text unchanged |
| body-desktop-dark.png | same goal line in dark | right: same shift, same text |
| body-mobile-light.png | wrapped line 2 starts trend -0.1 kg/week, BASE a dot | right: no separator at head |
| body-mobile-dark.png | same wrapped line in dark | right: same |
### Outside the change
none
### Done-when
- invalidation via queryKeys.bodyGoal, red-first test — met: E1, E6; key matches bodyGoalQuery(to)
- null rate keeps trend label; separator off wrapped-line head — met: E2, E3, E6
- falsifier experiments (1) hard-code key, (2) label inside formatRate — met: E1, E2
- vitest src/body+settings green; make check green — met: E7 (171), E8 (GREEN)
- make visual: changed PNGs listed with reasons — met: E9; run not re-run, container cost
- make check then check-task — met: E8; pending: check-task after make land
- Scope: Touch files plus four named baselines; BodyPage.test.tsx line per Main Amendment — met: diffstat
### Observations
- Run dir holds no amendment file for the BodyPage.test.tsx approval; it exists only in the claim.
- settings/integrity.ts:26 still invalidates the body-goal prefix; out of this task's Touch per the claim.
### Not reviewed
- make visual and check-task re-runs left to main after land.
