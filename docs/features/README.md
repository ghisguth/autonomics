# The Autonomics workflow — who does what, and how to run it

The operating manual for building Autonomics with agents. The rules every agent reads are in `AGENTS.md` ("Agent
workflow"); the reasons are in [DECISIONS.md](DECISIONS.md). It is agent-replay-benchmark's workflow (skills, tiers,
check levels, falsifier contract) with LetUsCook's checked-in registry, briefs, reports and batches.

## 1. The pieces
| Piece | Where | What |
| :-- | :-- | :-- |
| Registry | `docs/features/registry.yaml` | milestones, tasks, batches: the single source of sequence and status |
| Brief | `docs/features/briefs/<ID>.md` | the complete input of one task (template: `templates/brief.md`) |
| Run dir | `docs/features/runs/<ID>/` | `falsifier.md` (every round); logs (`*.log`) are gitignored |
| Report | `docs/features/reports/<ID>.md` | what changed and the proof (template: `templates/report.md`) |
| Batch | `docs/features/batches/<B>.md`, `<B>.review.md` | the plan, and the boundary review with the next proposal |
| Spec | `docs/features/<slug>.md` | optional, for a feature bigger than one task (template: `templates/spec.md`) |
| Stamps | `$(git rev-parse --git-path arg)/` | `base`, `falsifier-go`, `check-task.pass`, `batch-base`, `check-batch.pass` |

## 2. Roles

| Role | Skill | Runs on | Reads | Writes | Never |
| :-- | :-- | :-- | :-- | :-- | :-- |
| Orchestrator | `arg-orchestrate` | main session | registry, hand-backs | fix rows and fix briefs | code, commits of its own |
| Architect | `arg-brief` | Opus subagent | the task row, the code | one brief | implements |
| Implementer | `arg-implement` | Sonnet subagent | its brief + named files | code, tests, commits, report | reviews itself |
| Falsifier | `arg-falsify` | Opus subagent, spawned and resumed by the implementer | brief, diff, claim | `falsifier.md` rounds | fixes, commits |
| Reviewer | `arg-review` | Opus subagent at the batch end | the whole batch | review file, new rows | closes the batch |
| Process owner | `arg-process` | the user's Opus session, plan mode | skills, checks | workflow changes | changes in the session of the failure |

The same skills run on Claude Code (`.claude/agents/`), Antigravity (`.agents/agents/`) and Oh My Pi (`.omp/agents/`).

## 3. The loop
```
  arg-review proposal ──user approves──▶ make start-batch            (batch(<B>): opened)
        ▲                                       │
        │                    ┌──── per task, strictly in order ─────────────────────────────┐
        │                    │ arg-brief (T2 without a brief) → docs/features/briefs/<ID>.md │
        │                    │ make start-task ID=<ID>          (task(<ID>): started)       │
        │                    │ red test → implement → make check → commit                   │
        │                    │ falsifier: TASK (T1) or CODE+TASK (T2), resumed until GO     │
        │                    │ tools/check.py stamp → make check-task                       │
        │                    │ report → make end-task ID=<ID>   (task(<ID>): done)          │
        │                    └──────────────────────────────────────────────────────────────┘
        │                                       │
        └── arg-review ◀── make check-batch (local deploy + e2e) ◀──┘
                 │
                 └──▶ make end-batch REVIEW=…  (batch(<B>): closed; milestone closed on MILESTONE-DONE)
                      make deploy-prod (user's go-ahead; needs check-batch.pass)
```

## 4. Commands
| Command | Does |
| :-- | :-- |
| `make status-short` / `make status` | milestones and tasks, current batch |
| `make next` | the next step with `[x]` per stage done and `<- YOU ARE HERE`, and the exact command |
| `make order` | open tasks in dependency order, the open batch's run order first (the order `make next` runs) |
| `make show ID=M1.4` | one task row |
| `make brief ID=M1.4` / `make report ID=M1.4` | the brief or report through mdcat (`ARGS=--cat`: plain text) |
| `make status ARGS=--color` | every read target takes `ARGS`: `--color[=always\|never\|auto]`, `--no-color` |
| `make start-batch [IDS=M1.1,M1.2]` | open a batch (from the approved review proposal, or the given ids) |
| `make start-task ID=…` / `make end-task ID=…` | start and finish a task (a fix group: `ID=M1.7,M1.8`) |
| `make check` / `make check-task` / `make check-batch` | the three gates |
| `make end-batch REVIEW=docs/features/batches/<B>.review.md` | close the batch with the review's verdict |
| `.venv/bin/python tools/arg.py add …` | a new task row (`--milestone --title --tier --kind [--depends] [--notes]`) |
| `make batch-add IDS=M1.2,M1.3 [NEXT=1]` | move existing tasks (any milestone) into the open batch, in dependency order |
| `.venv/bin/python tools/arg.py unblock|note|depends …` | answer a blocked task, append a note, change dependencies |
| `.venv/bin/python tools/arg.py retitle ID --title … --why …` | a new title (not when done or cancelled); the old one goes to a note |
| `.venv/bin/python tools/arg.py reject|block|fail|cancel|retier|promote|batch-remove …` | the other transitions |

## 5. How to start working (for the user)
1. `make status-short` and `make next`.
2. No batch open: run `/arg-review` on the last batch (or, for the first batch, pick tasks from `make order`), approve
   a proposal, then `make start-batch` (or `make start-batch IDS=…`).
3. Run `/arg-orchestrate` in a main session (Claude Code, Antigravity or `omp`). It runs the batch to the end, runs
   `make check-batch`, spawns `arg-review`, and prints the batch report.
4. Read the review, approve, `make end-batch REVIEW=…`; deploy to prodserver with `make deploy-prod` when you want.
5. Workflow wrong? Open an Opus session in plan mode with `/arg-process` — not in the session where it went wrong.

## 6. Session hygiene
- Opus where the input is small (briefs, diffs, reviews); Sonnet for long implementation. The committed file is the
  cache: a cold session reading a brief is cheaper than a warm one carrying a transcript.
- One writer at a time in a checkout; a second agent only for read-only work.
- Nothing polls: long commands run in the background and the harness wakes the session.
- On a diagnostic turn: "explain first, change nothing — including reverting — until I say so".
