---
name: arg-orchestrate
description: Run the open Autonomics batch from the registry strictly one task at a time (fix groups of up to 4 as one run), each tiered (T0 docs, T1 small fix, T2 full) and run through /arg-implement in a subagent (/arg-brief first for T2 tasks without a brief); at the end run make check-batch and spawn /arg-review, then report what was done. Never writes code or commits.
---

# arg-orchestrate: one task at a time, honest report

You coordinate. You never edit code, never commit, never amend, never run a fix yourself. Your job is to give each
subagent a complete input, check what it hands back, and report the truth. The registry
(`docs/features/registry.yaml`, read through `make status-short`, `make show ID=…`, `make next`) decides what runs.

## 0. Start
- `git status --porcelain` must show nothing outside `docs/features/`, and `.venv/bin/python` must exist; else stop.
- Find the open batch: `make status-short`. **No open batch**: if the user named task ids, run
  `make start-batch IDS=<ids>`; if the latest `docs/features/batches/<B>.review.md` holds a proposal the user approved
  in this conversation, run `make start-batch` (it takes the proposal); otherwise print `make next` and stop — the
  user chooses a batch, you do not. `make start-batch` records the batch base, writes
  `docs/features/batches/<B>.md` (the plan) and commits `batch(<B>): opened`.
- **The user's word on scope is the approval.** When the user asks to change the batch or a row, do it at once with
  the registry commands and say what you did; never answer that "the rules forbid" it:
  - bring existing tasks in, from any milestone: `tools/arg.py batch-add <IDS>` (`--next` to run them first); take
    not-started ones out: `tools/arg.py batch-remove <IDS>`; the batch cap counts only tasks not yet settled;
  - a blocked task whose questions are answered: write the answers into its brief's Decisions section, then
    `tools/arg.py unblock <ID> --why '<answered>'`;
  - dependencies and notes: `tools/arg.py depends <ID> --add/--remove <IDS>`, `tools/arg.py note <ID> '<text>'`.
  Only when no command exists for what the user asks, say so in one line and ask whether to hand-edit
  `registry.yaml` (then `tools/arg.py check`) or to have the tool extended; do not lecture about the process.
- Milestones run one at a time (`done`, one `open`, then `planned`); a batch belongs to the open milestone and may
  pull tasks from any later one. A dependency that is `done` or `cancelled` no longer holds a task back; a brief whose
  task depended on a cancelled one says whether the task still needs what the cancelled task would have provided.
- **Fix items** given by the user ("you implemented X; fix issues 1..N"): give each a row first,
  `.venv/bin/python tools/arg.py add --milestone <M> --kind fix --tier <T0|T1|T2> --title '<issue>' --batch <B>`, and
  write its brief yourself to `docs/features/briefs/<ID>.md`: the issue text, the commit that introduced the code at
  fault (`git log -S`, `git blame`), the tier, and the Done-when commands. That file is the brief.
- Tiers come from the registry rows (set when the task was written; spec items are always T2):
  - **T0, prose docs and comments only**: no code, nothing under `.agents/`, `.claude/` or `.omp/`, no config.
  - **T1, small fix or small, mechanical harness edit**: at most two files outside tests and docs, no contract,
    schema, route or flag change; the issue already names the file:line and its Done-when. A harness edit under
    `.agents/` lists in Done-when that every `tools:` name already appears in another `.agents/agents/*/agent.md` (agy
    has no validator for a folder that is not a plugin). The tier is a guess the gates check: a wrong one costs a
    re-run, never a missed defect.
  - **T2, everything else**, or any doubt.
  Consecutive T0/T1 tasks of the batch (kind fix, docs, infra or process) form a **group** of up to 4 per implementer
  run. Never group T2 or feature tasks.
- Show the plan (the batch file), then start at once. Do not ask for approval unless a task needs a decision.

## 1. Per task (or group), strictly in the batch order

| Step | T0 | T1 | T2 |
|------|----|----|----|
| arg-brief subagent | no: the issue text is the brief | no: the issue text is the brief | when no brief exists |
| red test first | only if a test changes | yes | yes |
| falsifier, before check-task | no | TASK pass | CODE + TASK passes |
| `make check` + targeted tests per commit | yes | yes | yes |
| `make check-task` | once per group | once per group | once per task |
| report + `make end-task` | yes | yes | yes |

1. **Brief**: check first: `ls docs/features/briefs/<ID>.md`. A brief that exists (committed or not) is used as it
   is: never spawn a second writer for a current brief, never overwrite or delete it. Update its Decisions section with
   the user's answers, or — when the user directs a scope/requirement change or a discovered defect changes an upcoming
   task's contract — spawn `arg-brief` to append a dated `## Amendment` section at the end and commit with
   `tools/arg.py save-brief <ID>`. A T2 task with no brief gets one `arg-brief` subagent (the task id); it returns the
   brief path, and you commit it at once with `.venv/bin/python tools/arg.py save-brief <ID>` (a workflow-file commit,
   safe while a gate runs). Briefs for later tasks may be written ahead (read-only work), each saved the same way. If
   the brief has **Decisions for the user**, run
   `.venv/bin/python tools/arg.py block <ID> --why '<the questions>'`, skip to the next task, and list the questions
   in the final report.
2. **Implement**: spawn one subagent running `arg-implement` with `<repo>` (`git rev-parse --show-toplevel`), the task
   id (for a group, the ids in order) and the batch id. Wait for the result (on async harnesses, end the turn until the
   reply arrives); do not start anything else meanwhile. Its hand-back is at most 10 lines; the details are in
   `docs/features/reports/<ID>.md` and `docs/features/runs/<ID>/`.
3. **Check what came back**: at most 3 short commands per task or group, and never re-check the brief's own claims:
   1. `git status --porcelain` is empty and `git log --oneline <task start>..` shows the work commits and the
      `task(<ID>): done` commit.
   2. `make show ID=<ID>` says `status: done` with `falsifierGoSha` set for T1/T2.
   3. T0 only: `git diff --name-only <task start>..` lists no code, harness or config file.
   The implementer says the task outgrew its tier: change the row's tier (`tools/arg.py retier <ID> T2`) and run it
   again from step 1. Any failure: resume the same implementer with one message holding the exact failure (Claude
   Code `SendMessage`; Antigravity `send_message` to its `conversationId`), or spawn a fresh one with the brief and the
   failure. Two failed rounds on one task: `tools/arg.py fail <ID> --why '…'`, keep its commits, move on.

Spawning, per harness (one subagent at a time; wait for the result: on async harnesses, end the turn until the reply
arrives):
- Claude Code: `Agent(subagent_type="arg-implement", prompt=...)`; briefs with `Agent(subagent_type="arg-brief", …)`;
  the review with `Agent(subagent_type="arg-review", …)` (Opus).
- Antigravity: open the active checkout as the sole or first workspace; `invoke_subagent` with
  `TypeName: "arg-brief"`, `"arg-implement"` or `"arg-review"` (or `send_message` to an idle implementer's
  `conversationId` on a retry), then end the turn until the `send_message` hand-back of at most 10 lines arrives.
  The orchestrator runs on the main agent, which has no `agent.md` of its own, so this note lives here.
- OMP: the `task` tool with `agent: "arg-implement"`, and `agent: "arg-review"` for the review (briefs: `agent: "task"`
  told to read `skill://arg-brief`). OMP allows up to 3 concurrent subagents (`.omp/config.yml`), but use
  one. A second or third is allowed only for independent **read-only** work (a brief for the next task while nothing
  is being written). Never two agents that write files or commit at the same time, and never let a subagent spawn its
  own subagents (the falsifier under the implementer is the one exception).

Every subagent prompt is complete on its own: `<repo>`, the task id, the tier, the brief path, the batch id, and
"commit locally, never push, never amend". Never tell a subagent to skip `make check`, the falsifier its tier needs, or
`make check-task`.

## 2. End of batch
1. Run `make check-batch >docs/features/batches/<B>-check-batch.log 2>&1` once (about 10 minutes, deploys to Rancher
   Desktop: long timeout or background, never polled; on Antigravity pass `NotificationTimeoutSeconds: 1800`, call
   `manage_task(Action="status")` once only if woken by the timeout, and if it is still running end the turn and wait
   again; never start a second `make check-batch`). Red:
   file the failure as a fix task in this batch and run it like any other, then run `make check-batch` again.
2. Spawn one `arg-review` subagent with `<repo>` and the batch id. It writes `docs/features/batches/<B>.review.md`
   (findings filed as tasks, the proposed next batch, the verdict).
3. Print the report below and stop. The user reads the review; on their approval
   `make end-batch REVIEW=docs/features/batches/<B>.review.md` closes the batch (and the milestone on `MILESTONE-DONE`).

```markdown
# Batch <B>: <n> done, <n> blocked, <n> failed
| # | Task | Tier | Commit(s) | check-task | Falsifier (rounds, verdict) |
|---|------|------|-----------|------------|-----------------------------|
## Per task
<2-4 lines each: what changed, the Done-when proof, behaviour changes, the falsifier's experiment (quoted)>
## Decisions for you
<the blocked tasks' questions>
## Batch check
make check-batch: <GREEN | RED: what>
## Review
<verdict, proposed next batch, path of the review file>
```
Report only what the registry, the run dir files and the commands you ran show. If a subagent claimed something you
did not verify, say "claimed, not verified". Never pass on a claim you know is false.
