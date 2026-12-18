# M3.44 — falsifier

## Round 1 — b9777fe3 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I deleted each added rule group in `falsify-M3.44` (`SA1402`, `react-refresh`, `IDE0052`,
`validation`, `ApiGoldenSnapshotTests`, and the caller/mock/count-pin/`internal` bullets) and re-ran each matching
`grep -n -E` check; I expected exit 1 for each deleted group and exit 1 for banned phrases; all five brief-named
groups turned exit 1, banned phrases stayed exit 1, and `mock` / `count pin` / `internal` turned exit 1.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted `SA1402` lines (37, 119-120) in `W/.claude/skills/arg-brief/SKILL.md`, ran `grep -n -E 'SA1402'`, restored | Done-when 1 | caught: `E1_EXIT=1` (0 matches); restored cleanly |
| E2 | Deleted `react-refresh` lines (38-39, 121-122) in `W/.claude/skills/arg-brief/SKILL.md`, ran react-refresh `grep -n -E`, restored | Done-when 2 | caught: `E2_EXIT=1` (0 matches); restored cleanly |
| E3 | Deleted `IDE0052` / `AnalysisMode=All` lines (117-118) in `W/.claude/skills/arg-brief/SKILL.md`, ran IDE0052 `grep -n -E`, restored | Done-when 4 | caught: `E3_EXIT=1` (0 matches); restored cleanly |
| E4 | Deleted validation lines in `SKILL.md` (83-85, 125-127) and `brief.md` (20-21), ran validation `grep -n -E` on both, restored | Done-when 5 | caught: `E4_SKILL_EXIT=1`, `E4_TPL_EXIT=1`; restored cleanly |
| E5 | Deleted `ApiGoldenSnapshotTests` lines in `SKILL.md` (40-43, 86-88, 128-130) and `brief.md` (22-23), ran `grep -n -E 'ApiGoldenSnapshotTests'` on both, restored | Done-when 6 | caught: `E5_SKILL_EXIT=1`, `E5_TPL_EXIT=1`; restored cleanly |
| E6 | Deleted caller/mock/fixture/count-pin/`internal` bullets in `SKILL.md` (32-35, 92-93, 123-124), ran both `grep -n -E` patterns, restored | Done-when 3 | caught: `mock` / `count pin` / `internal` returned `EXIT=1`; including `fixture` matched pre-existing lines 29 and 145 (`EXIT=0`) |
| E7 | Ran banned-phrase `grep -n -E` on `SKILL.md` and `brief.md`, plus `git diff --stat` and removed-line count on `DECISIONS.md` | Done-when 8, 10 | caught: `BANNED_EXIT=1` (0 matches); 3 files changed, `0` lines removed from `DECISIONS.md` |
| E8 | Verified cited repo refs (`Directory.Build.props:18`, `eslint.config.js:12`, `.editorconfig:469-470`, `ApiGoldenSnapshotTests.cs:67-74`, `form.ts:148`, `Baselines/Api/` 18 JSONs, `Baselines/ExportMarkdown.md`) | Done-when 1-6 | caught: all cited lines and symbols match; `Baselines/ExportMarkdown.md` exists only under `src/Autonomics.ComponentTests/` |

### Findings
none

### Outside the change
none

### Done-when
- `SA1402` rule under `## How` and `## Known traps` — met: `grep -n -E 'SA1402'` matched `SKILL.md` lines 37, 119
  (`EXIT=0`).
- `react-refresh` rule in `SKILL.md` — met: `grep -n -E 'react-refresh/only-export-components|react-refresh'` matched
  lines 39, 121 (`EXIT=0`).
- `mock|fixture|count pin|internal` and `## How` step 3 grepping `'*Tests*'` and `src/Autonomics/ClientApp/src/` —
  met: `grep -n -E` matched lines 29, 34, 93, 123, 145 (`EXIT=0`), step 3 (lines 32-35) covers all items.
- `IDE0052|AnalysisMode=All` in `SKILL.md` — met: `grep -n -E` matched lines 117-118 (`EXIT=0`).
- `[item 2]` SPA validation and `400`/`splitProblem` pin rules — met: `SKILL.md` lines 83-85, 125-126 and `brief.md`
  line 20 (`SKILL_EXIT=0`, `TPL_EXIT=0`).
- `[item 2]` `ApiGoldenSnapshotTests` and `ExportComponentTests.cs` rules — met: `SKILL.md` lines 40-43, 86-88,
  128-130 and `brief.md` line 22 (`SKILL_EXIT=0`, `TPL_EXIT=0`).
- `DECISIONS.md` entry `#77` after `#76` (line 870) — met: line 892, dated `2026-12-18`, records prose rationale,
  retired/tightened rules, `DECISIONS 70–76` unchanged, and "Now impossible" sentence.
- Scope (`git diff --stat`) and 0 lines removed from `DECISIONS.md` 1–76 — met: 3 files changed (`SKILL.md`,
  `DECISIONS.md`, `brief.md`), `81 insertions(+), 8 deletions(-)`, 0 removed lines in `DECISIONS.md`.
- Red first at BASE `ef886017` — met: `git show` on both files into failing-example `grep -n -E` returned
  `BASE_EXIT=1`; HEAD returned `HEAD_EXIT=0` (12 matches).
- Falsifier deletion experiments in `falsify-M3.44` — met: E1–E5 returned exit 1 when each group was deleted;
  banned phrases stayed `BANNED_EXIT=1`; scratch clean (`git status --porcelain` empty).
- SPA brief: none — met: no SPA source or visual baseline files changed.
- `make check` then `make check-task` green — pending: `make check-task` (including `tests-py`) runs on main after
  `make land`.

### Observations
- `SKILL.md:41` and `SKILL.md:130` write `Baselines/ExportMarkdown.md` without the `src/Autonomics.ComponentTests/`
  prefix used for `src/Autonomics.ComponentTests/Baselines/Api/<name>.json` on line 40; `test -e` confirms only the
  full path exists from the repo root.
- `SKILL.md:117` cites `Directory.Build.props` without line numbers (`:8,14` are `<TreatWarningsAsErrors>` and
  `<AnalysisMode>All</AnalysisMode>`).
- `SKILL.md` already contained the word `fixture` on lines 29 and 145 before this task, so the brief's
  `mock|fixture|count pin|internal` regex is broader than the newly added wording.

### Not reviewed
- `make check-task` (runs on main after `make land`, including `tests-py`).
- Re-running `make check` (per `arg-falsify` §2, already passed by the implementer; diff is prose-only markdown).
