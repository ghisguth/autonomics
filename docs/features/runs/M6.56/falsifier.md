# M6.56 — falsifier

## Round 1 — dfcd564f (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated each behaviour clause in my scratch worktree (dropped the body-goal invalidation, reverted
the chip label, removed the " · " separators, removed the `trend ` prefix, neutered the alert, dropped the floor-null
guard); I expected every one to go red, and all six did. At HEAD `npx vitest run src/body/ src/settings/` → 163
passed, `make check BASE=1a7bb4f` → GREEN, `make visual` → 86 passed / 26 skipped / exit 0, and all four changed
baseline PNGs match the claim's description old-vs-new.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped the body-goal invalidation, SettingsPage.tsx:42 | Done-when 1 | caught: its save test went red |
| E2 | Reverted the chip label, GoalCard.tsx:50 | Done-when 3 | caught: the "No floor saved" test went red |
| E3 | Dropped the three " · " separators, GoalCard.tsx:63-67 | Done-when 2 | caught: 3 tests red, card and BodyPage |
| E4 | Dropped the trend prefix, GoalCard.tsx:36 | Done-when 2 | caught: the trend-line test went red |
| E5 | Neutered the alert to return null, GoalCard.tsx:40 | Done-when 4 | caught: unit and BodyPage alert tests red |
| E6 | Dropped the chip's floor-null guard, GoalCard.tsx:50 | bug class | caught: it.each No-data case went red |
### Findings
none
### Outside the change
none
### Done-when
- Save invalidates `["body", "goal"]` in the same success path, vitest case asserts it — met: line present at
  SettingsPage.tsx:42 in the onSuccess path; E1 shows the test goes red without it; suite green.
- Weight line reads `73.0 kg · inside the band · trend -0.1 kg/week`, band/ETA shapes kept — met: E3/E4 show the
  tests guard separators and the `trend ` prefix; the desktop baseline crop reads exactly that line.
- Chip: null floor + unknown → "No floor saved" (neutral); saved floor + unknown → "No data" — met: E2 guards the
  first branch, E6 the second; neutral tone asserted as `text-muted` (StatusChip neutral).
- Failed goal read renders once `role="alert"` `Goal unavailable: {describeError(error)}` — met: E5 shows both the
  unit and the BodyPage wiring tests go red without it; the BodyPage test asserts exactly one alert with
  "Goal unavailable: HTTP 500".
- `npx vitest run src/body/ src/settings/` green; `make check` green — met: 163 passed (14 files) in the worktree;
  `make check BASE=1a7bb4f...` → check: GREEN (a fresh worktree needs BASE passed explicitly; the default
  root-commit BASE is a worktree artifact, not a defect).
- `make visual`: text changes in the shots that show it, accepted and listed — met: `make visual` in the worktree →
  86 passed / 26 skipped / exit 0; all four changed PNGs (body-desktop-light/dark, body-mobile-light/dark)
  inspected old vs new: the only diff is the weight line, plus on the two mobile shots the wrap-induced 20px
  downward shift (canvas 2838 vs 2818); all four are listed in the claim's Visual baselines line; no other PNG
  changed, no images added elsewhere.
- Falsifier experiments from the brief (drop invalidation → first case red; revert chip → third red) — met: E1 and
  E2, both red.
- `make check-task` green — pending: the falsifier never runs it; the implementer runs it after this GO.
### Observations
- Scope: the diff touches BodyPage.tsx, BodyView.tsx and BodyPage.test.tsx, which are not in the brief's Touch
  list. The implementer disclosed this and asked Main before touching them. Done-when 4 is unachievable without
  threading `goal.error` through BodyView (GoalCard is presentational, BodyView received only `goal.data`), so
  the literal Touch list makes the brief self-contradictory; I judged it under the purposive reading (minimal
  additive plumbing, wire contract and "Do not touch" list intact, implementer disclosed). Main should ratify
  the Touch-list expansion or amend the brief.
- SettingsPage.test.tsx uses the literal key `["body", "goal", "2026-11-12"]` rather than `queryKeys.bodyGoal`
  from the brief's Reuse note; the Done-when text itself writes the literal key, so this is compliant — nit only.
- With stale data plus a failed refetch (`goal.data` defined and `goal.error` set), the card renders and no alert
  shows; the brief is silent on that case and this matches react-query stale-while-error — informational.
### Not reviewed
- `make check-task` (forbidden for the falsifier; implementer runs it after GO).
- C# suites and other pages' baselines (no C# or other baseline changes in the diff).
