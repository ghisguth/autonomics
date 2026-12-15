# M4.47 — falsifier

## Round 1 — 546bee19 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I neutered each key line in the worktree and ran the pinning suites; all nine probes went red.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Drop `enabled` in queries.ts:86 | Done-when 2 | caught: page fetch pins + enabled pin red |
| E2 | Remove `Trophy` icon in ActivityDrawerView.tsx:139 | Done-when 4 | caught: top-set case red |
| E3 | Close `replace: true` to false in ActivityDrawer.tsx:45 | Done-when 3 | caught: close case red |
| E4 | Id check accepts any param in ActivityDrawer.tsx:36 | Done-when 3 | caught: non-numeric case red |
| E5 | Runs date button no-op in RunGroupView.tsx:149 | Done-when 5 | caught: its case red |
| E6 | Header button no-op in StrengthRoutineView.tsx:183 | Done-when 5 | caught: its case red |
| E7 | Drop `activities/7000` route in routes.ts:74 | gate: route set | caught: route-set case red |
| E8 | `activities/` to `activity/` in client.ts:251 | Done-when 1 | caught: URL pin red |
| E9 | Run `make visual` unmutated in the worktree | gate: make visual | caught: 82 passed, 26 skipped, exit 0 |
| E10 | `git ls-tree 5c5cf9f0` for the new files | Done-when 6 | caught: absent at BASE |

### Findings
none

### Outside the change
none

### Done-when
- client.ts + client.test URL pin — met: exact getJson line; pin red under E8, green at baseline
- queries.ts keys, resources, `enabled` + pins — met: E1 red; baseline green
- Drawer shell, helpers, classes, close-replace — met: E3, E4 red; baseline green
- View contents incl. BW, Trophy, hint, no-data lines — met: E2 red; baseline green
- Entry buttons + page wiring — met: E5, E6 red; drawer mounts on the two pages only
- Red first — met: new files absent at BASE (E10); pins sensitive via E1-E8
- Fixtures, routes, DTO pin — met: id 7000, BW via Pull Up; E7 red; fixtures green
- Light-only shots, dark skipped — met: spec :39,:46; PNGs in own tests: commit
- Falsifier experiments — met: E1, E2 (the brief's named pair)
- make visual green + goto grep + 8 identical — met: E9; grep matches claim
- make check / check-task — not re-run: forbidden to falsifier; main agent's gate

### Observations
- StatusBar.test.tsx (8 to 9) is off the Touch list but forced by the syncResources pin change.
- Two eslint-disable react-refresh comments in ActivityDrawer.tsx:17,25; decision 8 mandates the exports.
- Swim/other fall into the strength stat branch; the brief rows cover run and strength only.
- Zone hint renders for strength too (zones always empty), as claimed and per the brief's literal text.

### Not reviewed
- make check / check-task (forbidden to the falsifier; the main agent runs them).
- PNG pixel diffs beyond the committed-baseline compare that make visual passed (E9).