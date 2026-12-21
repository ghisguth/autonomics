---
name: arg-orchestrate
description: Run the open Autonomics batch from the registry, up to caps.lanes tasks at a time (caps.lanes 1 one task at a time; caps.lanes 2 or 3 that many lane worktrees, landed with make land and gated one at a time on main; fix groups of up to 4 as one run), each tiered (T0 docs, T1 small fix, T2 full) and run through /arg-implement in a subagent (/arg-brief first for T2 tasks without a brief); at the end run make check-batch and spawn /arg-review, then report what was done. Never writes code or commits.
---

# arg-orchestrate: up to `caps.lanes` tasks, landed and gated one at a time on main, honest report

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
    not-started ones out: `tools/arg.py batch-remove <IDS>`; re-order ones already in:
    `tools/arg.py batch-move <IDS> --next` (or `--before <ID>`); the batch cap counts only tasks not yet settled;
  - a blocked task whose questions are answered: write the answers into its brief's Decisions section, then
    `tools/arg.py unblock <ID> --why '<answered>'`;
  - dependencies and notes: `tools/arg.py depends <ID> --add/--remove <IDS>`, `tools/arg.py note <ID> '<text>'`.
  Only when no command exists for what the user asks, say so in one line and ask whether to hand-edit
  `registry.yaml` (then `tools/arg.py check`) or to have the tool extended; do not lecture about the process.
- Milestones run one at a time (`done`, one `open`, then `planned`); a batch belongs to the open milestone and may
  pull tasks from any later one. A dependency that is `done` or `cancelled` no longer holds a task back; a brief whose
  task depended on a cancelled one says whether the task still needs what the cancelled task would have provided.
- **Fix items** given by the user ("you implemented X; fix issues 1..N"): sort them by area (one view, one
  subsystem, one doc) and give each area one row of up to `caps.bundleItems` items, never a row per item (B013: 38
  review items became 38 units of ~40 min fixed cost each; DECISIONS 66). The first item makes the row,
  `.venv/bin/python tools/arg.py add --milestone <M> --kind fix --tier <T0|T1|T2> --title '<area: items>' --batch <B>`
  with `--fixes <X>` (X the task with the defect, or `none`; when X is itself a fix also
  `--user-word '<their words>'`); each further item is folded in,
  `tools/arg.py fold <ID> --title '<issue>' --fixes <X> [--tier T2] [--user-word …]` (the row's tier is its highest
  item's). `add` refuses a fix row past `caps.openFixes` not started in the batch: fold instead. Write the brief
  yourself to `docs/features/briefs/<ID>.md`: per item the issue text, the commit that introduced the code at fault
  (`git log -S`, `git blame`), and its Done-when line, tagged `[item <n>]` for each folded item. That file is the
  brief; `make start-task` and `make end-task` refuse it while an item has no tagged Done-when line, so an item
  folded after you wrote the brief (or the architect did) means amending it and `tools/arg.py save-brief <ID>`.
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
- Lanes: read `caps.lanes` from the registry header (`grep '^caps:' docs/features/registry.yaml`). At `1` run
  section 1; at `2` or `3` run section 2 (lane mode). Only the user changes it (`make set-cap LANES=2` or `LANES=3`,
  back with `make set-cap LANES=1`; each commits `workflow: caps.lanes <old> -> <new>`). Raising it is allowed with a
  task in progress (lowering below the units in progress is refused); a task started at `1` finishes in main, and no
  lane lands while main has its uncommitted work. A
  batch whose `docs/features/batches/<B>.md` names a pilot follows the pilot rule in `docs/features/README.md` §3
  (the `B002` pilot only; it is no standing pairing rule, and later batches may pair `T2 + T2`).
- **The TODO panel the user watches mirrors the registry.** `make todo` prints the whole list as one OMP `todo` call
  (`{"op":"init","list":[{"phase":…,"items":[…]}]}`: in progress, ready, blocked, the batch close); send that line
  verbatim as the call's arguments. Claude Code: `make todo ARGS=--plain` prints `status<TAB>phase<TAB>item` lines;
  replace the whole task list with them. A harness with no task list skips this. Send it to show the plan, then
  again before every subagent spawn, after every hand-back and after every registry command you run (a batch-add,
  block, fail, a row the review files, the batch close). The list is rebuilt whole, never patched: no `append`,
  `done`, `start` or `rm` of your own and no item you write. A todo error: send `make todo`'s line once more,
  unchanged; a second error: say so to the user in one line and go on (the registry is the truth, the panel its
  view). Then start at once; do not ask for approval unless a task needs a decision.

## 1. One lane (`caps.lanes` 1): per task (or group), in the batch order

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
   safe while a gate runs). A brief writer takes a lane slot (section 2): it is spawned only for the next unit to start,
   when its brief is missing or must be amended, never ahead for later tasks while the lanes are full. If
   the brief has **Decisions for the user**, run
   `.venv/bin/python tools/arg.py block <ID> --why '<the questions>'`, skip to the next task, and list the questions
   in the final report.
2. **Implement**: spawn one subagent running `arg-implement` with `<repo>` (`git rev-parse --show-toplevel`), the task
   id (for a group, the ids in order) and the batch id. Wait for the result (on async harnesses, end the turn until the
   reply arrives); do not start anything else meanwhile. Its hand-back is at most 10 lines; the details are in
   `docs/features/reports/<ID>.md` and `docs/features/runs/<ID>/`. A `BLOCKED <ID> permission: <command>` hand-back:
   `tools/arg.py block <ID> --why 'falsifier denied: <command>'` and ask the user; once allowed, unblock and resume
   the implementer, which resumes the same falsifier. A `BLOCKED <ID> premise: <command> -> <output>` hand-back:
   `tools/arg.py block <ID> --why 'premise: <command> -> <output>'`, then `arg-brief` appends an Amendment from that
   output (step 1) and you unblock and start the implementer again.
3. **Check what came back**: at most 3 short commands per task or group, and never re-check the brief's own claims:
   1. `git status --porcelain` is empty and `git log --oneline <task start>..` shows the work commits and the
      `task(<ID>): done` commit.
   2. `make show ID=<ID>` says `status: done` with `falsifierGoSha` set for T1/T2.
   3. T0 only: `git diff --name-only <task start>..` lists no code, harness or config file.
   The implementer says the task outgrew its tier: change the row's tier (`tools/arg.py retier <ID> T2`) and run it
   again from step 1. Any failure: resume the same implementer with one message holding the exact failure (Claude
   Code `SendMessage`; Antigravity `send_message` to its `conversationId`), or spawn a fresh one with the brief and the
   failure. Two failed rounds on one task: `tools/arg.py fail <ID> --why '…'`, keep its commits, then stop and ask
   the user before the batch closes. The answer is a reopen: the user or architect fixes the task's own brief, then
   `tools/arg.py reopen <ID> --why '…'` and the task runs again in this batch. Never file a new row for a task of the
   batch, never narrow its scope to close it, never defer it to the next batch (AGENTS.md, Agent workflow).

Spawning, per harness (at `caps.lanes` 1 one subagent at a time; wait for the result: on async harnesses, end the turn
until the reply arrives). Never a harness worktree: no Claude Code `isolation="worktree"` (`.claude/worktrees`
dirties main and the hooks block git there), no Antigravity `Workspace="branch"` or `"share"`, no OMP isolation:
- Claude Code: `Agent(subagent_type="arg-implement", prompt=...)`; briefs with `Agent(subagent_type="arg-brief", …)`;
  the review with `Agent(subagent_type="arg-review", …)` (Opus).
- Antigravity: open the active checkout as the sole or first workspace; `invoke_subagent` with
  `TypeName: "arg-brief"`, `"arg-implement"` or `"arg-review"` (or `send_message` to an idle implementer's
  `conversationId` on a retry), then end the turn until the `send_message` hand-back of at most 10 lines arrives.
  The orchestrator runs on the main agent, which has no `agent.md` of its own, so this note lives here.
- OMP: the `task` tool takes `{ context, tasks: [{ agent, name, task }] }`, with the agent inside each `tasks[]`
  entry, never top-level: `agent: "arg-implement"`, `"arg-brief"` for briefs and `"arg-review"` for the review.
  OMP allows up to 3 concurrent subagents per agent (`.omp/config.yml`), but use one. With `caps.lanes` above 1 the
  slots are the lanes (section 2), and a brief writer takes one of them. Never two agents that write files or commit
  at the same time, and never let a subagent spawn its own
  subagents (the falsifier under the implementer is the one exception).

Every subagent prompt is complete on its own: `<repo>`, the task id, the tier, the brief path, the batch id, and
"commit locally, never push, never amend" (in lane mode also `LANE=` and `R=`). Never tell a subagent to skip
`make check`, the falsifier its tier needs, or `make check-task` (in lane mode, main runs it after `make land`).

## 2. Lanes (`caps.lanes` 2 or 3): implement in lanes, land one at a time on main
Section 1's briefs, tiers, groups, check-what-came-back and failure rules hold; what changes is where the work runs.
Each unit implements in its own lane worktree `/tmp/autonomics/<checkout>/lanes/<ID>` (branch `lane/<ID>`, made by
`make start-task`); main alone writes the registry and runs `make land`, `make check-task` and `make end-task`, one
unit at a time. `make next` shows a row per lane and the next ready task whose Scope does not clash.
1. **Fill the lanes**: lanes in flight plus brief writers never exceed `caps.lanes`, so each model-server stream is a
   lane. For each free lane, the next ready unit in batch order; if its brief is missing or must be amended (section 1
   step 1), that free lane first runs the `arg-brief` writer, you save the brief, and then the unit starts there. Run
   `make start-task ID=<ID>` on main and keep its `LANE=` and `R=` lines. Refused (exit 1) because its Scope overlaps
   a unit in progress (a hard Scope clash or a manifest): do not fail or block it; try the
   next ready unit for that lane, and try the refused one again when a lane frees. Never force on your own judgment:
   only on the user's word in this session, `tools/arg.py start <ID> --force '<why, whose word>'` (decision 30).
2. **Spawn** one background `arg-implement` per started unit with `<repo>`, `LANE=<lane>`, `R=<run dir>`, the id(s),
   tier, brief path and batch id, and "lane mode: work only in LANE, stop at READY-TO-LAND". Claude Code: `Agent(...)`
   in the background (the completion notice wakes you); Antigravity: one `invoke_subagent` per lane, then end the turn
   until each `send_message` arrives. OMP: one background `task` call per lane, each with one `tasks[]` entry
   (`agent: "arg-implement"`), never one call holding every lane: a `task` call returns only when all its entries
   end, so a finished lane would wait for the slowest. `wait` for the next result.
3. **Land in arrival order**: queue the `READY-TO-LAND <ID> <sha>` hand-backs as they arrive and land the head of the
   queue only when no unit holds the landing (a landed unit holds it until its `make end-task`). Check first that
   `git -C <lane> status --porcelain` is empty and `git -C <lane> rev-parse HEAD` is that sha. Then on main
   `make land ID=<ID>` (its waits, NEW ROUNDs and landings go to `$R/lanes.log`):
   - exit `3`, `NEW ROUND: <reason>`: resume that implementer (in `LANE`) with the line, for one falsifier re-check
     round and a stamp (a baseline conflict or a red `make visual`: `make visual-accept` in the lane first, if the
     change is intended); its next `READY-TO-LAND` joins the back of the queue.
   - exit `1`, `no draft report in main`: resume that implementer (in `LANE`) to write it; never write it yourself.
   - exit `1` on a rebase conflict or workflow files in the lane: `tools/arg.py relane <ID> --why '<the refusal>'`
     (the old branch stays as `lane-old/<ID>-<n>`), then resume the implementer in the fresh `LANE` to cherry-pick
     what still applies from it and run a new falsifier round. A second such refusal of the same unit: stop that
     lane, leave it in progress and give the user the refusal verbatim. Any other exit `1` (a dirty tree, no stamp,
     docker down): fix the cause and land again. Never resolve, rebase or edit by hand. The other lanes go on.
   - exit `0`: `make check-task >"$R/check-task.log" 2>&1` on main (queued on the `tests` lock; background, never
     polled). Red: resume the implementer **in `<repo>` (main), not `LANE`**, with the failure; the unit keeps the
     landing. Its fix commit moves HEAD past `falsifier-go`, so it runs a falsifier re-check round and
     `tools/check.py stamp --task <ID>` on main and hands back `STAMPED <ID> <sha>`; run `make check-task` again.
     Two red rounds: `tools/arg.py fail <ID> --why '…'` (frees the landing, keeps `lane/<ID>`).
   - green: in `docs/features/reports/<ID>.md` refresh `Commit(s): … (HEAD <main sha>)` (the landed commits:
     `git log --oneline "$(cat "$(git rev-parse --git-path arg)/base")"..HEAD`) and `make check-task: GREEN (…)` from
     the log; `make end-task ID=<ID>` (removes the lane and its branch, the unit's scratch worktrees, frees the
     landing); run section 1 step 3's checks; fill the free lane (step 1) and land the next in the queue.
4. Never two `make land`, `make check-task` or `make end-task` at once: main lands, gates and ends one unit at a time.

## 3. End of batch
1. Run `make check-batch >docs/features/batches/<B>-check-batch.log 2>&1` once (about 10 minutes, deploys to Rancher
   Desktop: long timeout or background, never polled; on Antigravity pass `NotificationTimeoutSeconds: 1800`, call
   `manage_task(Action="status")` once only if woken by the timeout, and if it is still running end the turn and wait
   again; never start a second `make check-batch`). Red:
   file the failure as a fix task in this batch and run it like any other, then run `make check-batch` again. A RED
   gate (check-task or check-batch) keeps its report (`note: kept this RED run's report at …`); one that goes GREEN on
   a rerun with no change is named on a `## Gate reruns` line of the report or review with a registry id (a new row,
   or the known flake's), or `env: <cause>` for a deploy or smoke step only; `make end-task`/`end-batch` refuse
   otherwise.
2. Spawn one `arg-review` subagent with `<repo>` and the batch id. It writes `docs/features/batches/<B>.review.md`
   (findings filed as tasks, the proposed next batch, the verdict) and commits it with `make save-review`; a review
   it handed back untracked is not done (`make end-batch` refuses it).
3. The review filed the defects it found in this batch's tasks into this batch (`make status-short` shows them
   ready): run them like any other (sections 1 and 2), then `make check-batch` again (step 1). The review is not run
   again; each fix has its own falsifier. A row blocked as a fix of a fix is the user's question: list it under
   Decisions for you.
   A row the review filed outside the batch (`--fixes none`) is the user's question too: ask "pull <ID> into <B>
   before end-batch?" first in Decisions for you, and never call the batch finished while it waits; on a yes,
   `make batch-add IDS=<ID>` and run it here.
4. Print the report below and stop. The user reads the review; on their approval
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
