# B003 hand-off for the next orchestrator (written 2026-12-10, main e8ac18a)

Run `/arg-orchestrate` in `/Users/you/Code/Autonomics` (this checkout). `caps.lanes` is 3. Batch B003 is open and
belongs to milestone M1. UX polish has priority over everything else in the batch (the user's word).

## First, check the state
```bash
git status --porcelain
git log --oneline -15
make status-short
make order
ls docs/features/briefs/M4.2*.md
git worktree list | grep lanes
```

## Where each task stands
| Task | State | What the next orchestrator does |
| :-- | :-- | :-- |
| M1.52, M3.14–M3.17 | done | nothing |
| M1.53 (evidence) | landed on main; `make check-task` was running, log `docs/features/runs/M1.53/check-task.log` | see below |
| M4.20 (T2, charts/tables) | brief committed; **blocked** on 3 user decisions | ask the user (below) |
| M4.21 (T2, shell) | brief committed; **started**: lane `/tmp/autonomics/Autonomics/lanes/M4.21`, BASE 90efed02 | spawn its implementer |
| M4.22 (T2) | an arg-brief writer was running; `docs/features/briefs/M4.22.md` may exist uncommitted | use it as is if present |
| M4.23–M4.29 | no brief | write them (below) |

The `lane/M2.11` worktree belongs to M2.11's live week (blocked). Leave it alone.

### M1.53
If the log ends `check: GREEN`, do the following, then `make end-task ID=M1.53`:
- In `docs/features/reports/M1.53.md` (modified, not committed), set the `make check-task` line to GREEN.
- Make sure the report contains the current HEAD sha, because `make end-task` refuses without it.
If the log is red or unfinished, rerun `make check-task >docs/features/runs/M1.53/check-task.log 2>&1` in the background.

### M4.20: the user's open questions (each with a recommendation in the brief's Decisions section)
1. Header value on charts with 2 or more series. A: the first non-dashed series, with its label (recommended).
   B: a value only on single-series charts.
2. Which series keeps its dots as "sparse". A: the chart decides by density (fewer than half of the days between the
   first and last reading), so Acute load loses them (recommended, stays inside M4.20's files). B: change
   `wellnessFamilies.ts:124` to a line.
3. Y-tick decimals for units the row does not name: as listed in the brief (recommended).
Once the user answers, write the answers into the brief's Decisions section, commit with
`tools/arg.py save-brief M4.20`, then run `tools/arg.py unblock M4.20 --why '<answers>'`.

## Order (set in the registry with batch-move; `make order` shows it)
M4.20 and M4.21 first: every other polish row depends on both. Then M4.22, M4.24, M4.25, M4.26, then M4.27, M4.28,
M4.29. M4.23 waits for M4.22, since both edit the Dashboard. The registry enforces the dependencies, so a dependent
task cannot start until M4.20 and M4.21 are done or cancelled.

## Start at once, in parallel
1. **Lanes.** Spawn the M4.21 implementer now; its lane already exists, so do not run `start-task` again. When M4.20
   is unblocked, run `make start-task ID=M4.20` and spawn its implementer. The third lane fills as soon as a
   dependent task is ready. Until then it holds nothing: no other task in the batch is ready while M4.20 is blocked.
2. **Briefs.** Write every missing brief with arg-brief subagents, for M4.22 (only if missing), M4.24, M4.25, M4.26,
   M4.27, M4.28, M4.29 and M4.23. Each builds on the committed M4.20 and M4.21 briefs. M4.27's Decisions section
   must record the user's answer, already noted on the row: **A, two zoomed lines**. Fat-free mass and fat mass each
   get a line on an axis zoomed to its own range, styled like the weight chart, and the stacked bar goes. Commit each
   brief with `tools/arg.py save-brief <ID>`. If a brief has Decisions for the user, run `tools/arg.py block`.

Give each arg-brief writer these format rules. `save-brief` and `start-task` refuse otherwise:
- The Repo line is exactly ``Repo: `git rev-parse --show-toplevel` `` (never a home path).
- `## Scope` starts a line with `Touch:` and lists repo-relative paths in backticks
  (`src/Autonomics/ClientApp/src/...`, plus `src/Autonomics/ClientApp/visual/baselines/`).
- Every Markdown line is at most 120 columns, with no code span split across lines. Long commands go in fenced blocks.

## Lane-mode lessons from this batch
- Implementers cannot block on their falsifier or on long commands. Tell each to hand back
  `WAITING-FALSIFIER <ID> <sha>` (with the falsifier's agent id) and resume it when the verdict lands. A round-2+
  verdict often arrives as the falsifier's own message.
- Main runs `make land`, `make check-task` (in the background, logged to `$R/check-task.log`) and `make end-task`, one
  unit at a time.
- Before `make end-task`, record every NO-GO round with `tools/arg.py reject <ID> --class work|tests`. The report
  must contain the current HEAD sha, and Markdown must be within 120 columns (fenced blocks are exempt).
- Every changed baseline PNG goes under `## Visual baselines` in the report, one full name per line with its reason,
  never brace-grouped. M3.14's matcher counts only that.
- M4.20 and M4.21 both re-accept baselines. Whichever lands second will likely get exit 1 from `make land` on binary
  baseline conflicts. Give the user the refusal word for word and never resolve it by hand.
  A likely remedy, on the user's word: a fresh `make visual-accept` commit in that lane, rebased by `make land`.

## End of batch
1. `make check-batch >docs/features/batches/B003-check-batch.log 2>&1` (background). It passed earlier at 696a742,
   before the polish rows.
2. Hand the user **one** production deploy for M4.20–M4.29 together (`make deploy-prod`; they run it, avoiding the
   first minutes of an hour). Afterwards, check production read-only only.
3. Spawn arg-review for B003. M2.11 and M3.1 join the next batch when the live week ends (about 2026-12-19).
