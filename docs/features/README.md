# The Autonomics workflow — who does what, and how to run it

The operating manual for building Autonomics with agents. The rules every agent reads are in `AGENTS.md` ("Agent
workflow"); the reasons are in [DECISIONS.md](DECISIONS.md). It is agent-replay-benchmark's workflow (skills, tiers,
check levels, falsifier contract) with LetUsCook's checked-in registry, briefs, reports and batches.

## 1. The pieces
| Piece | Where | What |
| :-- | :-- | :-- |
| Registry | `docs/features/registry.yaml` | milestones, tasks, batches: the single source of sequence and status |
| Brief | `docs/features/briefs/<ID>.md` | the complete input of one task (template: `templates/brief.md`) |
| Run dir | `docs/features/runs/<ID>/` | `falsifier.md` (every round); logs (`*.log`) are gitignored, and `make end-task` moves a RED gate run's report here |
| Report | `docs/features/reports/<ID>.md` | what changed and the proof (template: `templates/report.md`) |
| Batch | `docs/features/batches/<B>.md`, `<B>.review.md` | the plan, and the boundary review with the next proposal; `make end-batch` moves a RED check-batch report here as `<B>-check-batch.red-….log` (gitignored) |
| Spec | `docs/features/<slug>.md` | optional, for a feature bigger than one task (template: `templates/spec.md`) |
| Stamps | `$(git rev-parse --git-path arg)/` | `base`, `falsifier-go`, `check-task.pass`, `batch-base`, `check-batch.pass`; `red/` keeps a RED gate run's report first (`make end-task` and `make end-batch` move them on; gitignored) |

## 2. Roles

| Role | Skill | Runs on | Reads | Writes | Never |
| :-- | :-- | :-- | :-- | :-- | :-- |
| Orchestrator | `arg-orchestrate` | main session, in the main checkout | registry, hand-backs | fix rows and fix briefs; lands lanes | code, commits of its own |
| Architect | `arg-brief` | Opus subagent | the task row, the code | one brief | implements |
| Implementer | `arg-implement` | Sonnet subagent, in its lane worktree above `caps.lanes` 1 | its brief + named files | code, tests, commits, report | reviews itself |
| Falsifier | `arg-falsify` | Opus subagent, spawned by the implementer; resumed for a re-check, on OMP a new session reading `falsifier.md` | brief, diff, claim | `falsifier.md` rounds | fixes, commits |
| Reviewer | `arg-review` | Opus subagent at the batch end | the whole batch | review file (committed by `make save-review`), new rows | closes the batch |
| Process owner | `arg-process` | the user's Opus session, plan mode | skills, checks | workflow changes | changes in the session of the failure |

The same skills run on Claude Code (`.claude/agents/`), Antigravity (`.agents/agents/`) and Oh My Pi (`.omp/agents/`).
No harness makes worktrees of its own (Claude Code `isolation="worktree"`, Antigravity `Workspace="branch"`, OMP
isolation): a lane is the worktree `tools/arg.py` makes.

## 3. The loop
```
  arg-review proposal ──user approves──▶ make start-batch            (batch(<B>): opened)
        ▲                                       │
        │                    ┌──── per task, in batch order ────────────────────────────────┐
        │                    │ arg-brief (T2 without a brief) → docs/features/briefs/<ID>.md │
        │                    │ make start-task ID=<ID>          (task(<ID>): started)       │
        │                    │ red first → implement → make check → commit                  │
        │                    │ falsifier: TASK (T1) or CODE+TASK (T2), re-checked until GO  │
        │                    │ tools/check.py stamp → make check-task                       │
        │                    │ report → make end-task ID=<ID>   (task(<ID>): done)          │
        │                    └──────────────────────────────────────────────────────────────┘
        │                                       │
        └── arg-review ◀── make check-batch (local deploy + e2e) ◀──┘
                 │    a defect in a task of this batch: add --fixes <ID> joins the batch → run it → check-batch
                 ├──▶ make save-review B=<B> REVIEW=…  (batch(<B>): review; again after a rejection)
                 └──▶ make end-batch REVIEW=…  (batch(<B>): closed; milestone closed on MILESTONE-DONE)
                      make deploy-prod (user's go-ahead; needs check-batch.pass)
```

Red first is the implementer's, in its tree: the tests the Done-when needs fail on the current code before the
change. A falsifier experiment is the falsifier's, in its scratch worktree only: it mutates or reverts code there to
show a test go red, never production code in the tree.

A batch fixes its own defects (decision 60): a row filed with `tools/arg.py add --fixes <ID>` for a task of the open
batch joins that batch, over the batch cap, and `make end-batch` refuses until it is done or cancelled. A defect in a
row that is itself a fix stops there: the row is blocked with the question, and joins only with
`--user-word '<the user's words>'`. Each falsifier round carries an `### Experiments` table (decision 61): an
experiment that escapes on the task's own claim (a Done-when clause, a fix line, the bug class, a gate it should move)
cannot sit under a GO; one on older code (`outside`) is filed with `--fixes none` and leaves the verdict alone.

### Lanes (`caps.lanes` 2 or 3)
`caps.lanes` is how many tasks may be in flight (decisions 27 and 29): `1`, `2` or `3`, set by the user with
`make set-cap LANES=2` or `LANES=3` (back with `make set-cap LANES=1`). Raising it is allowed with a task in progress;
lowering it below the units in progress is refused. Above `1`:
- `make start-task ID=<ID>` (on main) makes the lane worktree `/tmp/autonomics/<checkout>/lanes/<ID>` on branch
  `lane/<ID>` with its own BASE, and prints `LANE=` and `R=`. It refuses a unit whose Scope overlaps any unit in
  progress (or names a manifest); the orchestrator then tries the next ready unit and retries the refused one when a
  lane frees. On the user's word that the two cannot interfere, `tools/arg.py start <ID> --force '<why, whose word>'`
  starts it beside them anyway, a shared file or a real path overlap alike (decision 30). Still refused: no Scope, a
  manifest, a dependency, the cap, a blank reason. `docs/architecture/*.md` and `visual/baselines/` are soft: an
  overlap there is only a note (decision 33). The reason is printed, noted on the task in the `started` commit
  and logged to `runs/<ID>/lanes.log`. `make land` decides as always: the second to land gets a `NEW ROUND` (or
  exit `1` on a conflict).
- Every checkout and lane refuses a bad commit subject at commit time: the `tools/hooks/commit-msg` hook
  (`core.hooksPath=tools/hooks`, set by `make bootstrap` and `make start-task`) runs `tools/check.py subject` on the
  message, so a lane never costs a relane over one (decision 78). `--no-verify` skips it and `make check`'s history
  gate stays the backstop; rebase and cherry-pick never run it, so `make land` is unaffected.
- The implementer works only in `LANE` up to the falsifier stamp, writes the draft report in main, and hands back
  `READY-TO-LAND <ID> <sha>`. It never runs `make check-task` or `make end-task` there. `make land` refuses a unit
  whose members have no draft report in main, a T0 included (decision 53).
- Main lands the lanes in arrival order, one at a time: `make land ID=<ID>` rebases `lane/<ID>` onto main, then
  re-stamps (patch-id unchanged, nothing new in the Scope) or exits `3` with `NEW ROUND` (one more falsifier round in
  the lane, then land again). Baselines (decision 33): a conflict only on baseline PNGs takes main's and is a
  `NEW ROUND` (`make visual-accept` in the lane); when main's new commits and the lane both touch the SPA, `make visual`
  runs in the lane during the land (holding the registry lock), and red is a `NEW ROUND`. Exit `1` (any other conflict,
  a dirty tree, workflow files on the lane's net diff, docker down) stops the land; after a conflict or workflow files
  the orchestrator runs `tools/arg.py relane <ID> --why '…'` once (decision 34), a second refusal goes to the user.
  On `0` main is fast-forwarded and the unit holds the landing until its `make end-task`: `make check-task` (queued
  on the `tests` lock), the report's commits and HEAD refreshed, `make end-task`. A red `make check-task` is fixed on
  main, with a falsifier re-check round and a new stamp. Waits, NEW ROUNDs and landings go to `runs/<ID>/lanes.log`.
- `make end-task` refuses a task whose `falsifier.md` has more NO-GO rounds (a round with a CODE and a TASK NO-GO
  counts once; a `NEW ROUND` is none) than recorded rejections: `tools/arg.py reject <ID> --class work|tests`.
- Scratch worktrees are keyed by task: `/tmp/autonomics/<checkout>/worktrees/falsify-<ID>` and `undo-<ID>`.
  `make end-task` removes the ending unit's, and any whose task is neither in progress nor blocked, and refuses
  before its commit when one stays (decision 43). On OMP a project extension guards the falsifier's tool calls
  (edits, bash, the files a redirection or `tee` writes, and `cp`, `install`, `ln`, `mv`, `rm`, `rmdir`, `unlink`,
  `touch`, `mkdir`, `truncate` — copy/link kinds by their last operand (`-t DIR`, `--target-directory=`), the
  writers by every operand, also behind `env`, `timeout` and the like), so its changes stay in its scratch worktree
  and its verdict file (decisions 45, 56 and 63).

The B002 pilot rule is retired (decision 29).

## 4. Commands
| Command | Does |
| :-- | :-- |
| `make status-short` / `make status` | milestones and tasks, current batch (`OPEN=1`: without done and cancelled rows) |
| `tools/arg.py fold ID --title … --fixes ID\|none` | one more item on a ready fix row (`caps.bundleItems`); the brief tags it `[item <n>]` |
| `make todo` | the TODO panel as one OMP `todo` init call from the open batch (`ARGS=--plain`: Claude Code) |
| `make next` | the next step with `[x]` per stage done and `<- YOU ARE HERE`, and the exact command |
| `make order` | open tasks in dependency order, `batch.tasks` first (as `make next`), batch position, fix groups |
| `make order TASKS=M1.1,M1.2` | the lane forecast of a proposed set: `lane pairs: <free> free of <all>` and why each other pair clashes; the review copies the line |
| `make show ID=M1.4` | one task row |
| `make brief ID=M1.4` / `make report ID=M1.4` | the brief or report through mdcat (`ARGS=--cat`: plain text) |
| `make status ARGS=--color` | every read target takes `ARGS`: `--color[=always\|never\|auto]`, `--no-color` |
| `make start-batch [IDS=M1.1,M1.2]` | open a batch (from the approved review proposal, or the given ids) |
| `make start-task ID=…` / `make end-task ID=…` | start and finish a task (a fix group: `ID=M1.7,M1.8`) |
| `make land ID=…` | `caps.lanes` > 1: rebase the lane onto main, re-stamp or exit 3 NEW ROUND, fast-forward main |
| `make scratch ID=… [AT=<sha>]` | the falsifier's worktree `falsify-<ID>` at a commit, main's `.venv` and `node_modules` linked in; prints `W=` |
| `.venv/bin/python tools/arg.py aside <sha> --why …` | a commit on main that is not the in-progress unit's (`--own`: its work outside its Scope); `make end-task` refuses an unmarked commit outside the Scope |
| `.venv/bin/python tools/arg.py relane ID --why …` | a fresh lane at main's HEAD for a refused unit; the old branch stays as `lane-old/<ID>-<n>` |
| `make set-cap LANES=1\|2\|3` | change `caps.lanes` (or `CAP=batchTasks VALUE=6`, `CAP=openFixes`, `CAP=bundleItems`); commits the registry |
| `make check` / `make check-task` / `make check-batch` | the three gates; `make check` runs the new Python and new C# tests at BASE too; a RED gate run keeps its report, and an unchanged rerun that goes GREEN needs a `## Gate reruns` line naming a registry id (or `env:` when every failed check is an infrastructure step: `deploy` or `smoke`) |
| `.venv/bin/python tools/check.py verdict --task <ID>` | read-only: the newest falsifier round's verdict lines pass and the file lints as `make end-task` will; `stamp` refuses a file that fails it |
| `.venv/bin/python tools/check.py wrap <files>` | splits in place the Markdown lines the width rule flags, then lints the files; headings, tables and fences stay |
| `make visual` / `make visual-accept` | visual baselines: run by `check-task` when the SPA changed and always by `check-batch` (the `visual` lock); an intended change is accepted in its own commit and listed under `## Visual baselines` in the report (`docs/features/visual-testing.md`) |
| `.venv/bin/python tools/arg.py batch-facts <B> [--write <review>]` | the batch facts from the registry, the check-batch gate, the session logs' models and production's `/api/status`; `--write` makes them the review's hashed section 1 |
| `make save-review B=<B> REVIEW=…` | check the review as `make end-batch` will and commit only it (`batch(<B>): review`); again after a rejection |
| `make end-batch REVIEW=docs/features/batches/<B>.review.md` | close the batch with the review's verdict; refuses an uncommitted review |
| `.venv/bin/python tools/arg.py add …` | a new task row (`--milestone --title --tier --kind [--depends] [--notes] [--fixes <ID\|none>] [--user-word QUOTE]`) |
| `make batch-add IDS=M1.2,M1.3 [NEXT=1]` | move existing tasks (any milestone) into the open batch, in dependency order |
| `make batch-move IDS=M1.3 NEXT=1` / `BEFORE=M1.2` | change the run order of not-started tasks already in the batch |
| `.venv/bin/python tools/arg.py unblock|note|depends …` | answer a blocked task, append a note, change dependencies |
| `.venv/bin/python tools/arg.py reopen ID --why …` | a failed task back to ready with fresh rejection caps; its `lane/<ID>` is kept as `lane-old/<ID>-<n>` |
| `.venv/bin/python tools/arg.py retitle ID --title … --why …` | a new title (not when done or cancelled); the old one goes to a note |
| `.venv/bin/python tools/arg.py milestone-exit M --text … --why …` | a new exit condition (not when done); the old one goes to a note |
| `.venv/bin/python tools/arg.py milestone-add M --name … --exit … [--why …]` | a new planned milestone, before the M4 pool |
| `.venv/bin/python tools/arg.py reject|block|fail|cancel|retier|promote|batch-remove …` | the other transitions |

## 5. How to start working (for the user)
1. `make status-short` and `make next`.
2. No batch open: run `/arg-review` on the last batch (or, for the first batch, pick tasks from `make order`), approve
   a proposal, then `make start-batch` (or `make start-batch IDS=…`).
3. Run `/arg-orchestrate` in a main session (Claude Code, Antigravity or `omp`). It runs the batch to the end, runs
   `make check-batch`, spawns `arg-review`, and prints the batch report. On Oh My Pi start the session with
   `omp --thinking xhigh` and send `/skill:arg-orchestrate`: the flag outranks the level of a user-level model role, and
   since omp 19.8.5 the session's level caps every subagent's, so a lower one would hold arg-brief and arg-review below
   their `xhigh` (`.omp/config.yml`).
4. Read the review (the reviewer committed it); reject it and it is edited and saved again, or approve and run
   `make end-batch REVIEW=…`; deploy to prodserver with `make deploy-prod` when you want.
5. Workflow wrong? Open an Opus session in plan mode with `/arg-process` — not in the session where it went wrong.

## 6. Session hygiene
- Opus where the input is small (briefs, diffs, reviews); Sonnet for long implementation. The committed file is the
  cache: a cold session reading a brief is cheaper than a warm one carrying a transcript.
- One writer per tree: main, and above `caps.lanes` 1 each lane worktree; a second agent in a tree only for read-only
  work. Main alone writes the registry and lands, gates and ends tasks, one at a time.
- Nothing polls: long commands run in the background and the harness wakes the session.
- On a diagnostic turn: "explain first, change nothing — including reverting — until I say so".
