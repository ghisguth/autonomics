# Agent notes for Autonomics

Autonomics is a private, single-user health and fitness system: Garmin Connect and FitIndex data land verbatim in
Postgres, get projected into daily, activity and body-composition tables, and feed an interactive report (Readiness
Throttle, weekly rollups, like-for-like runs, strength progression). .NET 11 API + React 19 SPA on k3s: Rancher Desktop
locally (`https://localhost/autonomics/`), the production cluster named in `deploy/site.env`. It
replaces the Python proof of concept (the POC checkout, `POC_DIR`). User documentation starts at `README.md`.

## Where the knowledge lives
| Question | Read |
| :-- | :-- |
| What are we building? | `docs/PROJECT.md` (source of truth for scope) |
| In what order, what is next? | `docs/ROADMAP.md`, then `make status-short` and `make next` (the registry decides) |
| How is it built? | `docs/architecture/ARCHITECTURE.md`, `DATA-MODEL.md`, `API.md`, `GARMIN.md`, `ANALYTICS.md` |
| What did the POC do? | `docs/architecture/POC-PORTING.md` |
| Deploy, data, secrets, backups | `docs/infra/` |
| How does the agent workflow run, and why? | `docs/features/README.md`, `docs/features/DECISIONS.md` |
| The original blueprint (verbatim, never edit) | `docs/ideas/blueprint-2026-12-08.md` |

If the docs and the code disagree, ask before proceeding; never assume which one is right.

## Skills
Skills live in `.claude/skills/` (Antigravity reads them through the `.agents/skills` symlink, Oh My Pi natively).
Load one skill, the most specific one; each names the others where they are needed.

| Skill | Use when |
| :-- | :-- |
| `arg-brief` | Architect: write the one-page brief for ONE registry task |
| `arg-implement` | Implement ONE task (or a fix group) from its brief, proven by the gates and the falsifier |
| `arg-falsify` | Reviewer: CODE and TASK passes that try to break the implementer's claim |
| `arg-orchestrate` | Run the open batch: up to `caps.lanes` tasks, landed and gated one at a time on `main` |
| `arg-review` | Batch boundary: review the batch, propose the next one, milestone verdict |
| `arg-process` | Change the workflow itself (skills, checks, tiers, registry shape). Opus, plan mode |
| `csharp-style` | Any C#: naming, analyzers, formatting, idioms, `.csproj` and central package rules |
| `csharp-testing` | Any C# test project: unit, component (WebApplicationFactory), end-to-end, tool tests |
| `dotnet-cli-tools` | Console apps under `tools/`: Generic Host, exit codes, stdout contract, golden output |
| `frontend-ux` | Any change under `src/Autonomics/ClientApp/src/`: tokens, Tailwind, layout, TS rules |
| `client-testing` | Vitest tests for the SPA |
| `k8s-declarative` | Anything under `deploy/` or touching a cluster |
| `python-tools` | Python under `tools/`: stdlib + PyYAML, ruff, unittest |

On Oh My Pi a skill is loaded with the `read` tool at `skill://<name>`, never through `eval`.

## Layout
- `src/Autonomics`: ASP.NET Core API, serves the SPA from `ClientApp/` (Vite build into `wwwroot/`) under the
  `/autonomics` path base. `src/Autonomics.Models` (wire DTOs), `.Garmin` (Garmin SSO/API client, FIT extraction),
  `.Analytics` (calculators, Readiness Throttle), `.Storage` (EF Core contexts, blob store), `.ServiceDefaults`
  (OpenTelemetry, health), `.Console` (rich console for tools), `.Testing` (shared test helpers).
- Tests: `src/Autonomics.Tests` and `src/*.Tests` (unit), `src/Autonomics.ComponentTests` (in-process app),
  `src/Autonomics.EndToEndTests` (deployed app), `tools/*.Tests`, `tools/*.ComponentTests`, `tools/tests/` (Python).
- `tools/Autonomics.Seeder` (C#: archive ↔ Postgres), `tools/Autonomics.MockGarmin` (local Garmin mock),
  `tools/check.py` (the gate), `tools/arg.py` (the registry), `tools/resource-lock.sh` (queue locks).
- `db/migrations`, `db/blobs/migrations`: dbmate SQL. `deploy/`: skaffold configs, manifests, scripts.
- `docs/features/`: `registry.yaml`, `briefs/`, `reports/`, `runs/<ID>/`, `batches/`, `templates/`.
- `resources/samples/`: committed, scrubbed sample payloads. `data/`: the local archive, gitignored.

## Rules
- Small commits, subject `area: subject` with an area from
  `api spa models garmin analytics storage console seeder mock db deploy tools tests workflow build docs data chore`;
  registry commits are `task(<ID>): …` and `batch(<B>): …` (made by `tools/arg.py`). The `tools/hooks/commit-msg` hook
  (`core.hooksPath`, set by `make bootstrap` and `make start-task`) refuses a bad subject at commit time; `--no-verify`
  skips it and `make check`'s history gate stays the backstop.
- **Never amend, squash, reset or force anything; never push; never `git rebase` by hand** — the only rebase is inside
  `make land` on an unlanded lane branch. A fix to committed work is a new commit on top. Stage with `git add <paths>`,
  never `-A` or `commit -a`.
- **No personal data in git**: no e-mail addresses, tokens, passwords, home paths, real names or GPS traces. The Garmin
  e-mail lives in a k8s Secret (`make garmin-secret-upload`); the Garmin password is never stored anywhere. `data/` is
  gitignored; samples under `resources/samples/` are scrubbed. `make check` scans added lines. Screenshots may show
  real health metrics (VO2 max, sleep scores) but never an identifier: e-mail, real or Garmin display name, home path,
  a hostname naming the owner, a GPS map. The owner's identifiers go in the gitignored `resources/redact.json`;
  `images` checks PNG metadata and names, and a falsifier round must name each added image it opened.
- **Never call the real Garmin API from development or tests**: use `tools/Autonomics.MockGarmin`. Never deploy to
  production (the `AUTONOMICS_PROD_CONTEXT` context of `deploy/site.env`) or touch its database without the user's
  go-ahead in this session.
- Heavy shared work (deploys, end-to-end runs, `make check-batch`, `make check-task` on the `tests` lock) goes through
  `tools/resource-lock.sh`; the make targets already do. Never poll or `sleep` in a loop: run long commands once in
  the background and wait for the completion notice.
- To look at an old commit use `git worktree add /tmp/autonomics/<checkout>/worktrees/<name> <rev>` and remove it
  after; never `git checkout <rev>` over work in this tree. A failure is "pre-existing" only if you reproduced it there.
- macOS: BSD grep has no `-P` (a `-P` check always reports clean); the shell is zsh, which does not word-split
  unquoted variables, so a check script that relies on splitting is a `#!/bin/bash` file. A verdict command (a gate,
  a test runner, `dotnet format --verify-no-changes`) is never piped: on OMP and Claude Code `tools/pipe_guard.py`
  blocks it and names the unpiped form; on Antigravity, which has no hook, this line is the rule.

## Invariants
- **dbmate owns all DDL** (`db/migrations`, `db/blobs/migrations`); EF Core maps existing tables and never migrates.
- **Raw is immutable, projections are recomputable.** Garmin payloads, FIT archives and FitIndex CSVs are stored
  verbatim; every derived table can be rebuilt from them (`POST /api/reprocess`). Never derive from derived data when
  the raw source is available.
- **Wire contract**: C# DTOs in `Autonomics.Models` are the contract; the SPA's TypeScript types and
  `wireContract.json` are locked to them by tests on both sides.
- **The `/autonomics` path base** is applied by the app (no Traefik strip-prefix); health probes are
  `/autonomics/livez` and `/autonomics/readyz`.
- **Internal routes** (`/api/internal/**`) require `X-Autonomics-Token`; in Production an unset token rejects.
- **Central Package Management**: versions only in `Directory.Packages.props`, append-only; a new project is listed in
  `Autonomics.slnx`. Tools under `tools/` keep their exit codes and stdout bytes as a contract.
- **Tests never write into the repository**; a test run leaves `git status` clean (`make check-task` verifies).

## Agent workflow
The registry `docs/features/registry.yaml` is the single source of sequence: milestones (`M0`–`M3` v1, `M4` backlog),
tasks (`M1.4`), batches (`B001`). Milestones run one at a time (`done`, one `open`, then `planned`); a batch belongs to
the open milestone and may pull tasks from any later one. Briefs, reports, falsifier verdicts and batch reviews are
committed under `docs/features/`. Subagents: `.claude/agents/`, `.agents/agents/` (Antigravity mechanics only there),
`.omp/agents/`.

- **Loop**: `arg-review` proposes a batch → the user approves → `make start-batch` → `/arg-orchestrate` runs each task:
  brief (`arg-brief`), `make start-task ID=…`, implement, falsifier until GO, `make check-task`, report,
  `make end-task ID=…` → `make check-batch` → `arg-review` (a defect in a task of the batch: `add --fixes <ID>` joins
  the batch, then run it and `make check-batch` again), which commits its review with `make save-review` →
  `make end-batch REVIEW=…`.
- **A batch task is never refiled**: a task of the open batch that failed or is not finished is reopened
  (`tools/arg.py reopen <ID> --why`), its own brief fixed (`save-brief`) and run again, in this batch. Never a new row
  for it (`add`, `--fixes` included: that is only for a defect in a done task), never its scope narrowed to close it,
  never deferred to a later batch. A task stuck at a falsifier cap stops and asks the user; the answer is a reopen.
- **Lanes**: up to `caps.lanes` tasks in flight (1 to 3, set by the user with `make set-cap LANES=…`). Above 1,
  `make start-task` makes a lane worktree `/tmp/autonomics/<checkout>/lanes/<ID>` and prints `LANE=` and `R=`; the
  implementer works only there (never `.claude/worktrees` or a harness worktree) up to the stamp and hands back
  `READY-TO-LAND <ID> <sha>`. Main alone writes the registry and, one unit at a time, runs `make land` (exit 3
  `NEW ROUND`: one more falsifier round in the lane; exit 1: `tools/arg.py relane` once, then ask), `make check-task`
  and `make end-task`. Scratch worktrees are per task (`worktrees/falsify-<ID>`). Runbook: `docs/features/README.md` §3.
- **Tiers**: T0 prose docs/comments only (no code, nothing under `.agents/ .claude/ .omp/`, no config): no falsifier.
  T1 small fix or small mechanical harness edit: falsifier TASK pass. T2 spec items, workflow or invariant changes,
  multi-file logic: CODE + TASK passes. The tier is checked by the gates, never taken lower than given.
- **Falsifier before the expensive gate**: the implementer commits, gets CODE/TASK GO, stamps it
  (`tools/check.py stamp --task <ID>`), then runs `make check-task`. Code changed after the stamp inside the Scope
  (or a shared file; with no Scope, any code) needs a new round. Re-checks continue the same verdict file
  `docs/features/runs/<ID>/falsifier.md` (every round): Claude Code and Antigravity resume the falsifier, OMP (no
  resume) starts a new one that reads that file first. Its scratch worktree comes from `tools/arg.py scratch <ID>`.
  A commit on main during a unit that is not its work: `tools/arg.py aside <sha> --why …` (end-task refuses an
  unmarked commit outside the unit's Scope). The stamp reads only the newest
  `## Round <n>`: `**CODE:** GO` (T2), `**TASK:** GO` (a fix group: one `**TASK (<ID>):**` line per item) and an
  `**Experiment:**` line and an `### Experiments` table with no escaped row on the task's own claim, never its sha:
  stamp only a fresh round that names HEAD, so after a fix or a `NEW ROUND` an
  old GO is never stamped again. The falsifier runs `tools/check.py verdict --task <ID>` before answering; the stamp
  refuses a file it fails.
- **Registry writes** go through `tools/arg.py` (`add`, `promote`, `retier`, `reject`, `block`, `unblock`, `reopen`,
  `fail`, `cancel`, `relane`, `note`, `retitle`, `milestone-exit`, `milestone-add`, `depends`, `batch-add`,
  `batch-remove`, `batch-move`, `fold`, and the make targets); each commits only its own files as
  `task(<ID>): …` or `batch(<B>): …`. The
  user's word on scope is the approval: carry it out with these commands. A dependency that is done or cancelled no
  longer holds a task back.
- **Stamps** live in `$(git rev-parse --git-path arg)`: `base`, `falsifier-go`, `check-task.pass`, `batch-base`,
  `check-batch.pass`. Workflow files (`docs/features/{briefs,reports,runs,batches}/`, `registry.yaml`) are inert: they
  never make the tree dirty for a gate.
- **Fix groups**: up to 4 consecutive T0/T1 fix tasks of one batch run as one implementer run
  (`make start-task ID=M1.7,M1.8`), one commit each, one falsifier round and one `make check-task`.
- **Bundles**: review items are filed one row per area, never per item: `tools/arg.py fold <ID>` adds an item to a
  ready row (up to `caps.bundleItems`); an open batch holds at most `caps.openFixes` fix rows not started. The brief
  tags each folded item's Done-when line `[item <n>]`; start-task and end-task refuse it otherwise.

Check levels (`tools/check.py`; style and content checks look at lines added since BASE):
- `make check` (about a minute): Python lint (ruff, strict ruff on added lines), Markdown width 120, commit subjects,
  personal data, AGENTS.md size (Antigravity's 24 KB rule-file limit), registry lint, `make` targets named in docs,
  `dotnet build` (warnings are errors), whitespace format of changed C#, solution and package rules, SPA type check,
  eslint, prettier, new Python and C# tests failing at BASE.
- `make check-task` (minutes, before a task is done): `check`, full `dotnet format` verify, C# unit and component tests,
  vitest, the Python suite when a path outside `src/` and `docs/` changed, `make visual` when the SPA or its
  baselines changed, a clean tree after the tests. Writes `check-task.pass`. `make check` also holds
  `visual-baselines`: a changed baseline PNG is listed under `## Visual baselines` in the report (`make end-task`
  enforces it).
- `make check-batch` (before a deploy, about 10 minutes): `check-task` from the batch base (`make visual` and the
  Python suite always), a deploy to Rancher Desktop with the end-to-end suite, and smoke requests through Traefik.
  Writes
  `check-batch.pass`; `make deploy-prod` refuses without it (`WHY='…'` overrides, only on the user's word).

There are no warnings: a finding fails or is an INFO note, and an old problem on a line you touch is yours.
`tools/check.toml` holds the strictness profile (`full`). A `# noqa: CODE` needs a
reason after the code; a deliberate exception is `# arg-allow: <C901|dup-func|getattr-default> <reason>`.
`make check V=1` shows every finding.

## Build, run, test
```bash
make bootstrap                # .venv, npm ci, dotnet restore
make build                    # dotnet build Autonomics.slnx
make test                     # C# unit + component tests (end-to-end tests opt out)
make test-py                  # tools/tests (Python)
make test-client              # vitest
make format                   # dotnet format + prettier
make dev-server               # API https://localhost:5201 with the Vite dev server behind it
make initialize-rancher       # first local deploy (namespaces, Postgres, secrets, migrations, app)
make deploy                   # build and deploy to Rancher Desktop
make e2e                      # end-to-end tests against the local deployment
```
C# files use tabs, LF, at most 240 columns; Python and Markdown use spaces and 120 columns. `dotnet format` runs
before every commit (`make format`); verify unpiped: `dotnet format Autonomics.slnx --verify-no-changes`.
