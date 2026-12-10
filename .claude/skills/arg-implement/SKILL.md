---
name: arg-implement
description: Implement ONE Autonomics registry task (or a fix group of up to 4) from its brief, proven by make check, a falsifier CODE/TASK pass before the expensive gate, make check-task, and a validated report closed with make end-task. Use for /arg-implement <ID>, or when spawned by /arg-orchestrate.
---

# arg-implement: one task, proven

You implement ONE task and prove it. Anything else you notice goes under "Found, not fixed" in the report.

## 0. Gate
- Input is a task id (`M1.4`) or a fix group (`M1.7,M1.8`). Read the row with `make show ID=M1.4`: its tier (T0, T1,
  T2) and its brief `docs/features/briefs/<ID>.md`. No brief: for T2, check that the file really is missing, then
  follow `.claude/skills/arg-brief/SKILL.md` to write it and `tools/arg.py save-brief <ID>`, then continue; for T0/T1
  the orchestrator's brief (issue text, Done-when) is required. An id alone is not a brief.
- Tiers change which steps run (the same table is in arg-orchestrate):
  - **T0, prose docs and comments only**: no `.cs`/`.ts`/`.tsx`/`.py`/`.sql`/`.yaml` change, nothing under
    `.agents/`, `.claude/`, `.omp/`, no JSON/TOML/Makefile/csproj config. Steps 0, 1, 3, 4, 7 and 8. No falsifier.
  - **T1, small fix or small, mechanical harness edit** (`.agents/`, `.claude/`, `.omp/`; put
    for `.agents/` changes, Done-when checks every `tools:` name against the other agents): every step; step 6 is the
    **TASK pass only**.
  - **T2, spec items, workflow behaviour changes, contract or schema changes, multi-file logic**: every step; step 6
    is the **CODE and TASK passes**.
  - Every tier proves it is done itself: after `make check-task` is GREEN, run every Done-when command again at HEAD
    and paste each command with its real output under Proof (a number or byte-identical claim included: the command
    that measures it, e.g. `cmp`).
  - When the work outgrows its tier (code or config in T0; in T1 a contract or schema change, a new route or flag, a
    third file outside tests and docs), stop before committing and say so in the report. Never take a lower tier than
    you were given.
- A fix group (up to 4 consecutive T0/T1 fix, docs, infra or process tasks of the open batch):
  `make start-task ID=M1.7,M1.8` starts them together with one BASE. Steps 1–4 run per item, in order, one commit
  each, with `make check` and the item's targeted tests before each commit.
  Step 6 is one falsifier round over the group (a TASK verdict per item); step 7 one `make check-task`; step 8 one
  report per item and `make end-task ID=M1.7,M1.8`.
- If the brief lists **Decisions for the user**, stop and print them. You make no design calls.
- Start the task with `make start-task ID=<ID>`. It refuses a dirty tree (stop: someone else's work is in the tree;
  workflow files under `docs/features/` do not count), checks the brief and the dependencies, marks the task
  in-progress and commits the brief with the registry, records the new HEAD as BASE, clears the previous task's
  markers, and prints the run dir as its `R=` line (`docs/features/runs/<ID>`); use that path as `$R`.
- `.venv/bin/python` must exist (`make bootstrap` otherwise). Never run bare `python3` for the tools.

## 1. Read
The brief, and the files it names. That is the complete list. Load the one convention skill the work needs
(`csharp-style`, `csharp-testing`, `dotnet-cli-tools`, `frontend-ux`, `client-testing`, `k8s-declarative`,
`python-tools`). If something is missing, stop and name it; guessing is the failure mode, asking is not.

## 2. Red first
Write the test(s) the brief's Done-when needs and run them: they must fail on the current code. Keep the command and
its failing output for the report. A test that passes now is not a test of this change (the only exception is a pure
refactor, marked with a `// passes-at-base: <reason>` or `# passes-at-base: <reason>` comment on the test).

## 3. Implement
Only the brief's scope. The rules that no check can enforce:
- Search before writing: reuse the helpers the brief names and any `git grep` finds. No second formatter, client,
  options class or constant.
- Fix the layering instead of working around it; no aliases, compatibility shims or test-only members.
- Report every behaviour change you cause or notice. Never edit a doc comment to hide one.
- Never contact the real Garmin API: only `tools/Autonomics.MockGarmin` (local or in-cluster). Never touch the
  production cluster or its database.
- No personal data in code, tests, fixtures or logs (names, e-mail, GPS, tokens).
- Never poll or `sleep` in a loop; run long commands once and read their output.
- Stop every process you start (dev server, MockGarmin, `dotnet run`, port-forwards) before you hand back.
- To look at an old commit, use `git worktree add /tmp/autonomics/<checkout>/worktrees/<name> <rev>` and remove it
  after; never `git checkout <rev>` or `git checkout -- <file>` over work in this tree.
- A failure is "pre-existing" only if you ran the same command at BASE in such a worktree and it failed there too.

## 4. Quick gate, then commit
`make check` sees uncommitted work too, so run it **before** each commit and keep the history clean: it must be GREEN.
There are no warnings: every finding fails, old debt on a line you touch included. Fix it in your code; never weaken a
rule, never add a `# noqa` without codes and a specific reason. A real exception in Python is
`# arg-allow: <C901|dup-func|getattr-default> <reason>`. In C#, **no new analyzer suppressions** are allowed:
`make check` (`cs-suppressions`) rejects any added or widened `.editorconfig` exemption, `#pragma warning disable`,
`[SuppressMessage]`, or `<NoWarn>` (see `csharp-style`); fix the code instead. Every FAIL prints
`means:` and `do:`; `make check V=1` shows all findings. Markdown lines stay within 120 columns. Run `make format`
before committing C# or SPA changes.
Then `git add <paths>` (never `-A`, never `commit -a`) and commit `<area>: <subject>` as the brief's plan names. A
later correction in this run is a new commit, made only after `make check` is green again. Never amend, rebase, reset,
squash or push.

## 5. Base
BASE is the sha `make start-task` recorded: `cat "$(git rev-parse --git-path arg)/base"`. Diffs below are against it.
Do not spawn the falsifier on a red check.

## 6. Falsifier (T1: TASK pass; T2: CODE + TASK) — before the expensive gate
1. Run the cheap Done-when commands at HEAD (not `make check-task`, not deploys) and keep their real output.
2. T2 only, the standard experiment yourself first: in a throwaway worktree of HEAD, undo each production hunk of your
   diff one at a time and run your new tests; each undo must turn one red. A hunk no test notices needs a test, or is
   not needed; fix that first. Put the list (hunk -> the test that went red) in the claim.
3. The claim: what changed, which tests went red then green, behaviour changes, each Done-when command with its output.
   Never add your reasoning about why it is correct.
4. **First round**: spawn the falsifier with **only** `<repo>`, the task id and tier, the brief path,
   `git diff <BASE>`, the claim, and `$R`. One call; wait for the result (on async harnesses, end the turn until the
   reply arrives):
   - Claude Code: `Agent(subagent_type="arg-falsify", prompt=...)`, then save the agent id it returns:
     `echo <id> > "$(git rev-parse --git-path arg)/falsifier-<ID>"`.
   - Antigravity: `invoke_subagent` with `TypeName: "arg-falsify"`; save its `conversationId` the same way.
   - OMP: the `task` tool with `agent: "arg-falsify"` (one task; never batch it with anything else).
5. **Re-check rounds resume the same falsifier**, so it keeps its context: give it only the fix commits
   (`git diff <sha it reviewed>..HEAD`) and what each fixes.
   - Claude Code: `SendMessage(to=<saved id>, ...)` (a finished agent resumes from its transcript; SendMessage may
     be a deferred tool: load it with `ToolSearch("select:SendMessage")` first).
   - Antigravity: `send_message` to the saved `conversationId`.
   - OMP (no resume): a new `arg-falsify` task given `$R/falsifier.md` (every earlier round) and the diff since the
     last reviewed sha. The committed verdict file is the durable context in every harness.
6. It appends a `## Round <n>` section to `$R/falsifier.md` with `CODE:` (T2) and `TASK:` verdict lines. On GO for
   every pass the tier needs: `.venv/bin/python tools/check.py stamp --task <ID>`. On NO-GO (wrong behaviour, missing
   proof, or a Done-when item not met): fix with new commits, record it with
   `.venv/bin/python tools/arg.py reject <ID> --class <work|tests>`, back to step 4, then resume the falsifier.
   Observations never trigger a commit. Three `work` NO-GOs: stop and report.

## 7. Task gate
`make check-task >"$R/check-task.log" 2>&1` (for a fix group, once after the last item). It must be GREEN, with zero
test failures. It takes minutes: run it once with a long timeout or in the background and wait for it to finish
(Claude Code: `run_in_background`, then the completion notice); never poll it. Red: fix with new commits; if
production code (`src/`, `tools/`, `db/`, `deploy/`) changed after the stamp, go back to step 4 and a new falsifier
round. Tasks never run `make check-batch` or deploy; the orchestrator does at the end of the batch.

## 8. Report
Write `docs/features/reports/<ID>.md` from `docs/features/templates/report.md`. When a falsifier ran, the Falsifier
section quotes the latest round's Experiment line verbatim from `$R/falsifier.md` (`make end-task` checks the quote).
Then `make end-task ID=<ID>`: it checks `check-task.pass` = HEAD, the stamp, the report (HEAD's sha, the quotes) and the
Markdown/personal-data rules on the workflow files, then marks the task done and commits the report, the run dir and
the registry as `task(<ID>): done`. Then remove the falsifier's worktree so the next task starts clean:
`git worktree remove --force /tmp/autonomics/<checkout>/worktrees/falsify` (ignore "not a working tree"). Hand back to
the parent at most 10 lines: commits, gate status, report path.

```markdown
# <ID>: <title> — GO
Commit(s): <sha subject> (HEAD <sha>)
## What changed
<3–6 lines, user-visible behaviour first>
## Proof
- Red before: `<command>` → <failing output line>
- Green after: `<command>` → <output line>
- Done when: each item → the command and its real output
- make check-task: GREEN (<n> tests, 0 failures)
## Behaviour changes
<none | each one>
## Falsifier (T1/T2)
> **Verdict:** <CODE: GO,> TASK: GO (round <n>)
> **Experiment:** *"<copied verbatim from falsifier.md>"*
## Found, not fixed
<none | one line each>
```
Every number comes from a command you ran in this run. If you did not measure it, write "not measured".
