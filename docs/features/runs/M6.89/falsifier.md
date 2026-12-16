# M6.89 — falsifier

## Round 1 — de308e3e (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** picker back in nav row in W; expected layout case red; it went red (not.toContainElement, 1 failed).

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | W: picker back in nav row; run AppShell.test.tsx | Done-when 2 | caught: layout case red |
| E2 | list all 86 baselines, split changed vs unchanged | Done-when 4 | caught: 39 changed, all desktop range routes |
| E3 | ffmpeg raw row-diff old vs new, all 39 | Done-when 4 | caught: rows 0-47 identical; dh +44/0/+31 |
| E4 | view Base dashboard + 6 new shots | Done-when 4 | caught: Base inline picker; new two-row header |
| E5 | make check in tree | Done-when 3 | caught: GREEN exit 0 |
| E6 | git show --name-only de308e3 | Done-when 4 | caught: 0 files outside baselines |
| E7 | E1 removes the new row gate and container | fix: AppShell.tsx:56 | caught: layout case red |
| E8 | showRange false and below-sm paths | bug class: AppShell.tsx:56 | caught: hyp/settings+mobile unchanged |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| interactions.spec.ts/activity-strength-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| interactions.spec.ts/garmin-login-desktop-light.png | banner shot: diff from r93; dh +44 | right: tabs row kept |
| interactions.spec.ts/strip-day-tags-desktop-light.png | sampled: tabs r1, picker r2, strip below; dh +44 | right: two-row header, labels level |
| interactions.spec.ts/sync-details-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/body-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/body-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/body-tape-desktop-light.png | sampled: tabs r1, picker r2, labels level; dh +44 | right: two-row header |
| pages.spec.ts/dashboard-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/dashboard-desktop-light.png | sampled: Base inline picker; new tabs r1, picker r2 | right: defect gone in new shot |
| pages.spec.ts/runs-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/runs-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/strength-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/strength-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/summary-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/summary-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/wellness-acclimation-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| pages.spec.ts/wellness-activity-desktop-light.png | tabs r1, picker r2; dh 0 (4000 cap); rows 0-47 = Base | right: cap explains dh 0 |
| pages.spec.ts/wellness-desktop-dark.png | sampled: tabs r1, picker r2 dark; dh 0 (4000 cap) | right: two-row header, labels level |
| pages.spec.ts/wellness-desktop-light.png | tabs r1, picker r2; dh 0 (4000 cap) | right: cap explains dh 0 |
| pages.spec.ts/wellness-load-desktop-light.png | tabs r1, picker r2; dh 0 (4000 cap) | right: cap explains dh 0 |
| pages.spec.ts/wellness-recovery-desktop-light.png | tabs r1, picker r2; dh 0 (4000 cap) | right: cap explains dh 0 |
| pages.spec.ts/wellness-sleep-desktop-light.png | tabs r1, picker r2; dh 0 (4000 cap) | right: cap explains dh 0 |
| pages.spec.ts/wellness-vitals-desktop-light.png | tabs r1, picker r2; dh 0 (4000 cap) | right: cap explains dh 0 |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | sampled: tabs r1, picker r2; dh +31 (800 floor) | right: two-row header, error legible |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | sampled: two rows; dh +31 (800 floor clamp) | right: header split, no identifiers |
| scenarios.spec.ts/api-error-runs-desktop-dark.png | tabs r1, picker r2; dh 0 (800 floor) | right: floor explains dh 0 |
| scenarios.spec.ts/api-error-runs-desktop-light.png | tabs r1, picker r2; dh 0 (800 floor) | right: floor explains dh 0 |
| scenarios.spec.ts/empty-body-tape-desktop-light.png | tabs r1, picker r2; dh 0 (short page, floor) | right: floor explains dh 0 |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | sampled: tabs r1, picker r2, empty state; dh +44 | right: two-row header |
| scenarios.spec.ts/empty-summary-desktop-dark.png | tabs r1, picker r2; dh 0 (short page, floor) | right: floor explains dh 0 |
| scenarios.spec.ts/empty-summary-desktop-light.png | tabs r1, picker r2; dh 0 (short page, floor) | right: floor explains dh 0 |
| scenarios.spec.ts/empty-wellness-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| scenarios.spec.ts/empty-wellness-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | banner shot: diff from r93; dh +44 | right: tabs row kept |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | banner shot: diff from r93; dh +44 | right: tabs row kept |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | tabs r1, picker r2; rows 0-47 = Base; dh +44 | right: signature as sampled |

### Outside the change
none

### Done-when
- AppShell.tsx own row below nav at sm+; nav keeps max-w-6xl+tabs; RangeSheet unchanged — met: AppShell.tsx:56-60
- Vitest red at Base, green after, class-only — met: E1 red; test asserts classes only (test:69-81)
- vitest green; make check green — met: 183 passed exit 0; make check GREEN exit 0
- make visual baselines in own commit — met: de308e3 baselines-only; 39 two-row shots (E2-E4); report list pending
- Falsifier experiment — met: E7, layout case red with picker inline
- make check-task green — pending: runs after GO and stamp
- Report names README screenshots — pending: report not yet written

### Observations
- claim says 40 modified baselines; git diff --name-only gives 39 (claim list sums 39). Wording only.

### Not reviewed
- make visual not re-run (Docker run); baselines judged by E3/E4. check-task and report run after this GO.
