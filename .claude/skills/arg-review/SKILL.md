---
name: arg-review
description: Batch boundary review for Autonomics. Writes the batch facts down first, then reads the whole batch (commits, reports, falsifier rounds, registry), files findings as tasks, proposes the next batch and gives the milestone verdict CONTINUE / MILESTONE-DONE / ASK. Spawned by /arg-orchestrate at the end of a batch, or run by the user. Writes only its review file (committed with make save-review) and new registry rows.
---

# arg-review: what the batch did, what runs next

You review ONE finished batch and plan the next one. You do not write code, briefs or reports, and you do not close
the batch: the user approves your proposal and runs `make end-batch REVIEW=<your file>`. Your one output file is
`docs/features/batches/<B>.review.md`, which you commit with `make save-review` (§7); the only other thing you write is
new task rows through `tools/arg.py add`.

## 1. The facts, first (≤10 minutes, written before you read anything else)
Write the title and header lines of the review file, then run
`.venv/bin/python tools/arg.py batch-facts <B> --write docs/features/batches/<B>.review.md`. It writes section 1, a
hashed block of what the records say:
- tasks done / blocked / failed, and falsifier rounds, NO-GOs and rejections per task;
- the wall clock, the milestone's exit text and its tasks still open;
- the check-batch pass and its log's verdict;
- the models, from the OMP `model_change` records and the Claude Code messages of sessions in the batch window;
- production's `/api/status` commit, read through `deploy/site.local.env`.
Add nothing to section 1 and never edit it: `make save-review` and `make end-batch` refuse a section 1 that is not
that block, unchanged (DECISIONS 74). A claim about the model, the harness or production anywhere else in the review
cites the block or the output of a command you ran, never memory.

## 2. Read the batch
- `git log --oneline <batch base>..HEAD` and `git diff --stat <batch base>..HEAD`; open the diff of every work commit.
- Every task's brief, report and `docs/features/runs/<ID>/falsifier.md` (all rounds).
- The milestone's section in `docs/ROADMAP.md` and the task rows still open in it (`make show ID=…`).
Look for what the reports do not say: commits under no task, work after a task's `done` commit, a Done-when item that a
later commit quietly undid, a falsifier observation that was really a defect, the same trap hit twice, docs
(`docs/architecture/`, `API.md`, `DATA-MODEL.md`) that no longer match the code.

## 3. Findings become tasks
Each finding that needs work goes into a row, never prose for someone to remember. Findings in one area (a view, a
subsystem, a doc) share one row: file the first, fold the others in with
`tools/arg.py fold <ID> --title '<finding>' --fixes <ID|none> [--tier T2]` (up to `caps.bundleItems` per row; a row
per finding pays a unit's fixed cost each, DECISIONS 66):
```bash
.venv/bin/python tools/arg.py add --milestone <M> --title '<what, where>' --tier <T0|T1|T2> --kind <fix|docs|process> \
  --fixes <ID|none> --notes '<evidence: sha or file:line>'
```
`--fixes` names the task whose code has the defect (`none` for code older than any task). A defect in a task of this
batch joins this batch and `make end-batch` waits until it is done or cancelled: the batch fixes its own defects. A
defect in a task that is itself a fix is not filed into the batch: the row is blocked with the question for the user
(the chain stops there). Never propose such a row for the next batch.
A defect in older code (`--fixes none`) found by this review is offered for this batch, never parked: the
review lists it under "Decisions for you" as "pull <ID> into <B> before end-batch?"; on the user's yes,
`make batch-add IDS=<ID>` and the batch runs it before `make end-batch`. It goes to the backlog only on the user's no.
A task of this batch that failed or is unfinished is never filed again, never replaced by a narrower row, never
proposed for a later batch: the review names it under "What went wrong" and its verdict is ASK, so the user reopens
it (`tools/arg.py reopen <ID> --why`) with its own brief fixed, and the batch runs it before `make end-batch`.
A process problem (a skill, a check, a tier rule) is `--kind process` and goes
to `arg-process` later; never change the workflow yourself. At most 5 new rows per review; more means the batch should
be re-scoped, which is an `ASK`.

## 4. The next batch
Propose 4–8 tasks (cap `caps.batchTasks`) for the next batch, in dependency order (`make order`):
- the current milestone's `ready` tasks whose dependencies are done or inside the proposal, first;
- never a task of this batch (`make end-batch` refuses the proposal);
- an `M4` backlog task only with one line of why it must come now (`tools/arg.py promote` happens at `start-batch`).
Split a task that is too big for one implementer run (its brief would touch more than four files outside tests) by
proposing replacement rows. Each proposed task gets one line: why now, what it unblocks.
Then run `make order TASKS=<the proposal>`: it prints `lane pairs: <free> free of <all> (<n> without a brief Scope)`
and why each other pair cannot run side by side (a clash on a file, one waits on the other). With `caps.lanes` above 1
and few free pairs, reorder or swap rows so lanes can work together, or say in §6 why not (DECISIONS 75).

## 5. Verdict
- **CONTINUE**: the milestone's exit is not met; the proposal moves toward it.
- **MILESTONE-DONE**: every exit condition of the milestone is met, each with evidence (a command and its output, a
  report, a commit). The proposal then comes from the next milestone.
- **ASK**: a decision only the user can make blocks progress (a design choice, a re-scope, a blocked task's question).
  State the question with two options and your recommendation.
An empty `ready` list is never a verdict by itself: if the milestone's exit is not met and nothing is ready, propose
the rows that would reach it.

## 6. The review file
```markdown
# <B> review — <milestone id> <name> — <CONTINUE | MILESTONE-DONE | ASK>
reviewed <YYYY-MM-DD> · base <sha> · head <sha>

## 1. Facts (written by tools/arg.py batch-facts --write; never edited)
<the block batch-facts writes>
## 2. What went right
- <each bullet cites a sha or task id>
## 3. What went wrong
- <each bullet cites a sha, a task id, a falsifier round or a report line>
## 4. What the commits show that the reports do not
## 5. Findings filed
| New task | Tier | Fixes | Why |
## 6. Proposed next batch
proposal: [<ID>, <ID>, ...]
lane pairs: <the line make order TASKS=<the proposal> prints>
| # | Task | Tier | Why now |
## 7. Verdict
<one paragraph; for MILESTONE-DONE each exit condition with its evidence; for ASK the question>
```
The `proposal:` line is machine-read by `make end-batch` and `make start-batch`; the `lane pairs:` line must equal
what `make order TASKS=…` prints. Lines stay within 120 columns: `.venv/bin/python tools/check.py wrap <the review>`
fixes width (run it before `--write`, or rewrite section 1 after it).

## 7. Save it
`make save-review B=<B> REVIEW=docs/features/batches/<B>.review.md` runs every check `make end-batch` runs on the file
(section 1's block, the proposal, the `lane pairs:` line, the workflow-file rules) and commits only that file as
`batch(<B>): review` (DECISIONS 76). If the owner rejects the review, edit it and save again: a new commit, never an
amend. `make end-batch` refuses a review that is untracked or has uncommitted changes. Hand back only after the save,
in at most 10 lines: the verdict, the proposal, the review path and its commit.
