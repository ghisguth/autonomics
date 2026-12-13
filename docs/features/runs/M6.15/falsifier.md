# M6.15 — falsifier

## Round 1 — 3c570a50 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** Five mutations of `RunGroupView.tsx` in `/tmp/autonomics/Autonomics/worktrees/falsify-M6.15`,
each followed by `npx vitest run src/runs/` and `git restore`. (1) `{false && shared !== undefined && …}` in the
`<h2>`: `names the rule once in the header…` and `says no rule matched in the header…` red, plus the
`RunsPage` heading test (3 failed | 56 passed) — the one assertion the Amendment forces. (2) `showRule={false}`
on `<SessionTable>`: `shows each session's rule under its date when the group mixes rules` red (1 failed | 58
passed). (3) Back to `group.verdictSummary ?? noSummary(group)`: `prints the judged deltas once…` red (1 failed |
58 passed). (4) `lacksZones` reduced to `every(z4Min === null)`: the `passes-at-base` case
`says nothing about zones when no run has FIT heart rate` red — the guard is a real test. (5) Reduced to
`some(hrSource !== "unknown")`: `says nothing about zones when a session has Z4 minutes` red. I expected each
mutation to kill exactly the test that pins it; each did, and `git status --porcelain` was empty after every
restore. Then I detached the worktree to BASE `616ff309`, copied the HEAD test file over the BASE component and
ran it: exactly the five new/rewritten cases red (5 failed | 49 passed), as claimed. At HEAD:
`npx vitest run src/runs/` 59 passed, the whole client suite 1008 passed, `npm run build` built, the hex grep
empty, `make visual` 76 passed 20 skipped exit 0, and I opened all four changed `runs-*.png` baselines.

### Findings
1. none

### Done-when
- New/changed cases, Amendment version, red at Base — met: at BASE `616ff309` with the HEAD test file,
  exactly the two header cases, `prints the judged deltas once…`, the mixed-rule case and the Settings case
  fail (5 failed | 49 passed);
  the two `it.each` guards carry the `passes-at-base` comment and mutations (4) and (5) each turn one red.
- Cell-index edits NOT made (Amendment), `shows a session in its columns…` unchanged — met: the diff touches no
  cell index; `git diff 616ff309..HEAD -- src/Autonomics/ClientApp/src/runs/RunGroupView.test.tsx` shows no edit
  near `:292-297`, `:296`, `:303-304`, `:311-313`, `:330-331`.
- Other tests on the path stay green — met, with one forced exception: `npx vitest run` (whole ClientApp) →
  `Test Files 73 passed (73)`, `Tests 1008 passed (1008)`; `RunsPage.test.tsx:22` had to change because the
  Amendment puts ` · no rule matched` inside the `<h2>`, and mutation (1) shows that assertion is the only
  casualty. Meaning unchanged, one string.
- Narrow commands — met: `npx vitest run src/runs/` → `2 files, 59 passed`; `npm run build` → `✓ built in 1.48s`,
  0 errors; `grep -En '#[0-9a-fA-F]{3,6}' src/runs/RunGroupView.tsx` → no output (exit 1).
- Visual baselines — met in substance: `git show --stat 3c570a5` lists only the four `runs-*.png` baselines;
  `api-error-runs-*` untouched and green under `make visual`. Opened all four: each header
  reads `Threshold 13 sessions · rule Threshold`, `… · rule Intervals`, `… · rule Long easy`,
  `Trail 1 session · rule Trail`; the fixture summary sentences are gone (only the `first 3 vs last 3 of 13 …`
  delta line remains); no new column (Date, Distance, Duration, Avg pace, Fastest 1 km, … Load as at Base) and
  no per-row rule text at 375 px; no Z4 hint (fixture `z4Min` never null). No identifiers beyond the fixture's
  synthetic data. `make visual` in the worktree → `20 skipped 76 passed (23.6s)`, exit 0.
- `make check` then `make check-task` green — not re-run here (the gate is the implementer's); every command
  feeding it that I could run cheaply is green above. The report `docs/features/reports/M6.15.md` does not
  exist yet, so its `## Visual baselines` list is unverified; the implementer writes it before `check-task`.

### Observations
- `RunsPage.test.tsx` is outside the brief's Scope `Touch` list, and the body's Done-when said it stays green
  unchanged. The Amendment's header text makes that assertion impossible to keep, so the one-line update is
  forced, not scope creep; the claim discloses it. No action.
- The `RunGroupView` doc comment is now one ~300-character line; the repo wraps prose at 120 columns.
  `npx prettier --check` on the three changed TS files passes (prettier does not wrap comments), so this is
  style only.
- A single-session group with no rule now reads `1 session · no rule matched`; consistent with
  `sharedRule`, just worth knowing it is not limited to Other groups of many runs.

### Not reviewed
- `make check` / `make check-task` (the gate) and the C#/Python side — no code outside the ClientApp and
  `ANALYTICS.md` changed, and the diff stat confirms it.
