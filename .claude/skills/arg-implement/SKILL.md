---
name: arg-implement
description: Implement ONE Autonomics registry task (or a fix group of up to 4) from its brief, proven by make check, a falsifier CODE/TASK pass before the expensive gate, make check-task, and a validated report closed with make end-task; in lane mode (LANE= given or printed by make start-task) it works only in the lane worktree and stops at READY-TO-LAND after the stamp. Use for /arg-implement <ID>, or when spawned by /arg-orchestrate.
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
  - Every tier proves it is done itself: after `make check-task` is GREEN (in lane mode: after the stamp, or a green
    `make check` for T0), run every Done-when command again at HEAD and paste each command with its real output
    under Proof (a number or byte-identical claim included: the command that measures it, e.g. `cmp`).
  - When the work outgrows its tier (code or config in T0; in T1 a contract or schema change, a new route or flag, a
    third file outside tests and docs), stop before committing and say so in the report. Never take a lower tier than
    you were given.
- A fix group (up to 4 consecutive T0/T1 fix, docs, infra or process tasks of the open batch):
  `make start-task ID=M1.7,M1.8` starts them together with one BASE. Steps 1–4 run per item, in order, one commit
  each, with `make check` and the item's targeted tests before each commit.
  Step 6 is one falsifier round over the group (a TASK verdict per item); step 7 one `make check-task`; step 8 one
  report per item and `make end-task ID=M1.7,M1.8`.
- If the brief lists **Decisions for the user**, stop and print them. You make no design calls.
- Start the task with `make start-task ID=<ID>` in `<repo>` (the orchestrator may have run it and passed you `LANE=`
  and `R=`). It refuses a dirty tree (stop: someone else's work is in the tree; workflow files under `docs/features/`
  do not count), checks that the brief is committed and lint-clean (saved with `tools/arg.py save-brief`) and the
  dependencies, marks the task in-progress and commits the registry. At `caps.lanes` 1 it records the new HEAD as
  BASE, clears the previous task's markers and prints the run dir as its `R=` line (`docs/features/runs/<ID>`). At
  `caps.lanes` 2 or 3 it makes the lane worktree `/tmp/autonomics/<checkout>/lanes/<ID>` on branch `lane/<ID>` with
  its own BASE and prints `LANE=` and `R=` (absolute). Use them as `$LANE` and `$R`; a `LANE=` line, given or printed,
  puts you in **lane mode** (section 0a). `LANE=` is the physical path (`/private/tmp/...` on macOS): `cd` to it
  exactly as printed, never to `/tmp/...`, or `dotnet build` loses the `.editorconfig` sections and fails on CS1591.
- `.venv/bin/python` must exist (`make bootstrap` otherwise). Never run bare `python3` for the tools.
- `<repo>` is the main worktree (the first `worktree ` line of `git worktree list --porcelain`); `<tree>` is where the
  code is written: `$LANE` in lane mode, else `<repo>`. `<checkout>` is `basename <repo>`. Scratch worktrees are
  keyed by the task (a group: its first id): `/tmp/autonomics/<checkout>/worktrees/undo-<ID>` for the hunk-revert
  experiment, `/tmp/autonomics/<checkout>/worktrees/falsify-<ID>` for the falsifier.

## 0a. Lane mode (`LANE=` set)
- Work solely inside the lane: `cd "$LANE"` before every command (`make check`, tests, `git`, the stamp) and give
  the file tools `$LANE/...` paths. Never edit or commit source files in `<repo>`. Never use `.claude/worktrees` or a
  harness worktree (Claude Code `isolation="worktree"`, Antigravity `Workspace="branch"`/`"share"`, OMP isolation).
- The workflow files live in `<repo>`: the brief, `$R/falsifier.md` and the report
  `<repo>/docs/features/reports/<ID>.md`. Write them there and never commit them in the lane (`make land` refuses a
  lane that commits workflow files); `make end-task` commits them on main.
- Never `git rebase`, merge or push the lane branch: `make land` (the orchestrator, on main) rebases it.
- Your last steps in a lane are the stamp (T0: a green `make check`), then the draft report and the `READY-TO-LAND`
  hand-back (section 8); `make land` refuses a unit with no draft report, a T0 included. No `make check-task`, no
  `make end-task` in a lane; the resumes are in section 9.

## 1. Read
The brief, and the files it names. That is the complete list. Load the one convention skill the work needs
(`csharp-style`, `csharp-testing`, `dotnet-cli-tools`, `frontend-ux`, `client-testing`, `k8s-declarative`,
`python-tools`). If something is missing, stop and name it; guessing is the failure mode, asking is not.
Before any code, run the brief's Failing example and its premise at BASE (a coverage gap: its mutation, in
`worktrees/undo-<ID>`). If either does not reproduce, stop and hand back `BLOCKED <ID> premise: <command> -> <output>`;
the orchestrator blocks the task for an Amendment. A brief's claim is checked by the first one to act on it.

## 2. Red first
Write the test(s) the brief's Done-when needs and run them: they must fail on the current code. Keep the command and
its failing output for the report. A test that passes now is not a test of this change. Exceptions, each marked with a
`// passes-at-base: <what it keeps>` or `# passes-at-base: <what it keeps>` comment on the test: a pure refactor's
test, a test-only task's lock of existing behaviour (judged at the batch base), and a code task's guard of behaviour
the change must keep (a no-regression test next to the new ones). `make check` runs every new test at BASE and names
each one that passes there, so add the comment before the falsifier's round, never after its GO.
Red first is yours and runs in `<tree>`. A brief's **falsifier experiment** (undoing the fix to show a test go red,
mutating code) is the falsifier's, in its scratch worktree only: never revert production code in `<tree>` to show red.

## 3. Implement
Only the brief's scope. The rules that no check can enforce:
- Search before writing: reuse the helpers the brief names and any `git grep` finds. No second formatter, client,
  options class or constant.
- Fix the layering instead of working around it; no aliases, compatibility shims or test-only members. This rule
  beats a brief that asks for a seam (M6.68): `make check` refuses an internal member or SPA export only tests use
  (`test-seam`); hand back `BLOCKED <ID> brief: <the seam it asks for>` for an Amendment.
- Report every behaviour change you cause or notice. Never edit a doc comment to hide one.
- Never contact the real Garmin API: only `tools/Autonomics.MockGarmin` (local or in-cluster). Never touch the
  production cluster or its database.
- No personal data in code, tests, fixtures or logs (names, e-mail, GPS, tokens).
- Never poll or `sleep` in a loop; run long commands once and read their output.
- Stop every process you start (dev server, MockGarmin, `dotnet run`, port-forwards) before you hand back.
- To look at an old commit, use `git worktree add /tmp/autonomics/<checkout>/worktrees/<name>-<ID> <rev>` and remove
  it after; never `git checkout <rev>` or `git checkout -- <file>` over work in `<tree>`.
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
Any change under `ClientApp/src/`, `ClientApp/visual/`, `index.html`, `vite.config.ts` or `package*.json` also runs
`make visual` (the gate does it too, on the `visual` lock). An intended baseline change is `make visual-accept` in its
own commit `tests: accept visual baselines for <why>`, never mixed with code; the report then lists every added,
changed or deleted PNG with its reason under `## Visual baselines` (`make end-task` fails an unlisted or wrongly
listed one) and states the `make visual` runtime. Never run `make visual-accept` to get a gate green.
Then `git add <paths>` (never `-A`, never `commit -a`) and commit `<area>: <subject>` as the brief's plan names. A
later correction in this run is a new commit, made only after `make check` is green again. Never amend, reset, squash
or push, and never `git rebase` by hand.

## 5. Base
BASE is the sha `make start-task` recorded, read in `<tree>`: `cat "$(git rev-parse --git-path arg)/base"` (a lane
has its own; `make land` moves it). Diffs below are against it. Do not spawn the falsifier on a red check.

## 6. Falsifier (T1: TASK pass; T2: CODE + TASK) — before the expensive gate
1. Run the cheap Done-when commands at HEAD (not `make check-task`, not deploys) and keep their real output.
2. T2 only, the standard experiment yourself first: in a throwaway worktree of HEAD
   (`/tmp/autonomics/<checkout>/worktrees/undo-<ID>`, removed after), undo each production hunk of your diff one at a
   time and run your new tests; each undo must turn one red. A hunk no test notices needs a test, or is not needed;
   fix that first. Put the list (hunk -> the test that went red) in the claim.
3. The claim: what changed, which tests went red then green, behaviour changes, each Done-when command with its output,
   and under `Visual baselines` each added, changed or deleted baseline PNG with its reason (the lines the report's
   `## Visual baselines` will carry; the falsifier judges the PNGs against them). Never add your reasoning about why
   it is correct.
4. **First round**: spawn the falsifier with **only** `<repo>`, `<tree>`, the task id and tier, the brief path,
   BASE, `git diff <BASE>`, the claim, and `$R`. One call; wait for the result (on async harnesses, end the turn until
   the
   reply arrives). Save its id in **main's** arg folder, keyed by the task, so a lane round and a fix round on main
   resume the same falsifier: `F="$(git -C <repo> rev-parse --path-format=absolute --git-path arg)/falsifier-<ID>"`.
   - Claude Code: `Agent(subagent_type="arg-falsify", prompt=...)`, then `echo <agent id> > "$F"`.
   - Antigravity: `invoke_subagent` with `TypeName: "arg-falsify"`; save its `conversationId` to `"$F"`.
   - OMP: the `task` tool with `{ context, tasks: [{ agent: "arg-falsify", name, task }] }`: `context` names the
     task id, `<repo>` and `<tree>`; the agent goes in the `tasks[]` entry, never top-level; exactly one entry, never
     batched with anything else.
5. **Re-check rounds continue the same verdict file**: resume the falsifier where the harness can, so it keeps its
   context; give it only the fix commits (`git diff <sha it reviewed>..HEAD`) and what each fixes.
   - Claude Code: `SendMessage(to=<id in "$F">, ...)` (a finished agent resumes from its transcript; SendMessage may
     be a deferred tool: load it with `ToolSearch("select:SendMessage")` first).
   - Antigravity: `send_message` to the `conversationId` in `"$F"`.
   - OMP (no resume): a new `task` call, `{ context, tasks: [{ agent: "arg-falsify", … }] }`, given
     `$R/falsifier.md` (every earlier round) and the diff since the last reviewed sha. The committed verdict file is
     the durable context in every harness.
6. It appends a `## Round <n> — <sha reviewed>` section to `$R/falsifier.md` with `CODE:` (T2) and `TASK:` verdict
   lines. **Stamp only a fresh round**: `tools/check.py stamp` reads the newest round and never its sha, so after a
   fix commit, a `make land` NEW ROUND or a fix on main an old GO would stamp again. The newest round must be one the
   falsifier wrote for this HEAD: `grep -E '^## Round [0-9]+' "$R/falsifier.md" | tail -1` names
   `git rev-parse --short=8 HEAD` (in `<tree>`) and a higher round number than the one you last stamped; otherwise
   resume the falsifier first. On GO for every pass the tier needs, in `<tree>`:
   `.venv/bin/python tools/check.py stamp --task <ID>`. On NO-GO (wrong behaviour, missing proof, or a Done-when item
   not met): fix with new commits, record it with `.venv/bin/python tools/arg.py reject <ID> --class <work|tests>`,
   back to step 4, then resume the falsifier. Observations never trigger a commit. Three `work` NO-GOs: stop and
   report. A `BLOCKED <ID> permission: …` answer is no round and no rejection: stop and hand that line back as is.

## 7. Task gate (`caps.lanes` 1; in lane mode the orchestrator runs it on main after `make land`)
`make check-task >"$R/check-task.log" 2>&1` (for a fix group, once after the last item). It must be GREEN, with zero
test failures. It takes minutes: run it once with a long timeout or in the background and wait for it to finish
(Claude Code: `run_in_background`, then the completion notice); never poll it. Red: fix with new commits; if
your fix changed code after the stamp, go back to step 4 and a new falsifier round (the end-task gate refuses code
changed since the stamp inside the Scope or a shared file; with no Scope, any code). Tasks never run
`make check-batch` or deploy; the orchestrator does at the end of the batch.

## 8. Report
Write `<repo>/docs/features/reports/<ID>.md` from `docs/features/templates/report.md`. When a falsifier ran, the
Falsifier section quotes the newest round's whole Experiment paragraph verbatim from `$R/falsifier.md`, wrapped over
`>` lines at 120 columns (`make end-task` refuses a truncated or older-round quote). **Lane mode** stops here: the
report is a draft with the lane's pre-land commits, the Red/Green/Done-when outputs and
`make check-task: pending (main, after make land)`; stop every process you started and hand back a first
line `READY-TO-LAND <ID> <lane HEAD sha>` (`<ID>` as given to `make start-task`) with at most 9 more lines. At
`caps.lanes` 1: `make end-task ID=<ID>`: it checks `check-task.pass` = HEAD, the stamp, one recorded rejection per NO-GO
round, the report (HEAD's sha, the quotes) and the Markdown/personal-data rules on the workflow files, then marks
the task done and commits the report, the run dir and the registry as `task(<ID>): done`; it also removes the
unit's `falsify-<ID>`/`undo-<ID>` worktrees and any left by a task no longer in progress or blocked. Hand back to the
parent at most 10 lines: commits, gate status, report path.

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
> **Experiment:** *"<the newest round's whole Experiment paragraph, verbatim, wrapped over `>` lines at 120 columns>"*
## Found, not fixed
<none | one line each>
```
Every number comes from a command you ran in this run. If you did not measure it, write "not measured".

## 9. Lane resumes (the orchestrator resumes you after `make land`)
- **NEW ROUND** (`make land` exit 3, its `NEW ROUND: <reason>` line): the lane is rebased onto main, its BASE moved
  to main's HEAD and its stamp removed. In `$LANE`: `make check` (main's code came in); resume the same falsifier
  (`"$F"`) with the reason, `git diff <BASE>` and the sha it reviewed last, for one re-check round; check that round is
  fresh (step 6), stamp in `$LANE`, refresh the draft report's commits and Falsifier quote, and hand back
  `READY-TO-LAND <ID> <lane HEAD sha>` again. A NO-GO is fixed in the lane like any other.
- **`make check-task` red on main** after the landing: you are resumed **in `<repo>` (main), not the lane**, while the
  unit holds the landing; `<tree>` is now `<repo>`. Fix with new commits on main (`make check` first), resume the same
  falsifier over `git diff <sha it reviewed>..HEAD` for a re-check round, check it is fresh (step 6),
  `tools/check.py stamp --task <ID>` in `<repo>`, and hand back `STAMPED <ID> <HEAD sha>`; the orchestrator runs
  `make check-task` again.
