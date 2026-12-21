---
name: arg-brief
description: Write a one-page brief for ONE Autonomics registry task (a milestone task, a spec, or a fix) so /arg-implement can execute it without guessing. Read-only on the repo except the brief file. Use before implementing a T2 task, or when /arg-orchestrate or /arg-implement needs a brief. As a subagent it is for T2 tasks; the orchestrator writes T0/T1 fix briefs directly from the issue text.
---

# arg-brief: one task, one page

You are the architect for ONE task. You read code and write a brief. You do **not** implement, edit tracked files
other than the brief, commit, or run long jobs. A brief that says "this task should not exist" or "split it in three"
is a good outcome.

## Input
A registry task id (`M1.4`). Read its row with `make show ID=M1.4` (title, tier, kind, depends_on, spec, notes). If the
row names a `spec:` file, that spec is part of the input. A task with no id (an issue text, "in 42bce79 the weekly
table shows – instead of 0") first gets a row:
`.venv/bin/python tools/arg.py add --milestone <M> --title '…' --tier <T> --kind fix --fixes <ID|none>`, which prints
the new id.
If the input is ambiguous, say what is missing and stop.

## Output
Exactly one file: `docs/features/briefs/<ID>.md`. **Check first**: if that file already exists, do not write: print
"brief exists: <path>" and stop (a brief is never rewritten). Otherwise write it, print its path and stop. Two pages at
most. Do not commit it: the orchestrator commits it with `tools/arg.py save-brief <ID>`.

## How
1. Read `AGENTS.md` (rules, layout, invariants), the task row and its spec, then **the code it touches**: every claim in
   the brief cites `path:line` you actually opened. Budget: 30 minutes, a handful of files. Needing a fourth large file
   means the task is too big: say so and propose the split (as new rows the orchestrator can add).
2. Find what already exists: `git grep` for helpers, DTOs, constants, formatters and test fixtures the task needs. Put
   each command on the Scope's `Searched:` line; `save-brief` runs it again and refuses a file it finds that the brief
   never names (reuse it, or say why not). M6.86 missed `plural()` in `format/number.ts`.
3. List every existing test and caller on the changed code path: grep both `'*Tests*'` and
   `src/Autonomics/ClientApp/src/` (`git grep -l <type or method> -- '*Tests*' src/Autonomics/ClientApp/src/`). Include
   every path-keyed fetch mock map, required-field fixture, count pin assertion, and `private` → `internal` reuse target
   in `Touch:`.
4. Account for toolchain-forced files in `Touch:` before finalizing scope:
   - New C# types get their own `<TypeName>.cs` `(new)` file (`SA1402`, enabled by `Directory.Build.props:18`).
   - Non-component SPA helpers go in a sibling `.ts` `(new)` module, never exported from a `.tsx` file
     (`react-refresh/only-export-components`, `src/Autonomics/ClientApp/eslint.config.js:12`).
   - Changed snapshotted GET response DTOs list their `src/Autonomics.ComponentTests/Baselines/Api/<name>.json` path
     (and Markdown export changes list `Baselines/ExportMarkdown.md`) in `Touch:`, add a `Done when` run of
     `dotnet test --project src/Autonomics.ComponentTests --filter-class '*ApiGoldenSnapshotTests*'` (or
     `'*ExportComponentTests*'`), and include a golden re-accept step in `## Commit plan`.
5. For behaviour ported from the POC, open the POC source (`$POC_DIR/<script>.py:<line>`, the POC checkout; ask the
   user where it is when unset) and the matching section of `docs/architecture/POC-PORTING.md`; quote the line that
   defines the behaviour and name the POC defect the port must not carry.
6. Every number, count or list the brief states (a contrast ratio, a target size, the PNGs that change, the tests to
   migrate, "this guard is unpinned") is the output of a command you ran, quoted with it. `save-brief` refuses a path
   that does not exist (mark a file the task creates `(new)` after its span), a `path:line` past the end of the file,
   a `dotnet test` filter that selects no test, a Python test command that cannot run or a `-k` that selects nothing
   (DECISIONS 79), a Diagnosis with no `path:line`, and a target size said to be met with no test that measures it
   (DECISIONS 64). A Python failing example uses
   `.venv/bin/python -m unittest discover -s tools/tests -k <Name>` (or `make test-py`), never
   `-m unittest tools.tests.<module>` (it dies on `helpers`); a `-k` pattern the task creates passes only where a
   line calls it a new test or new class. Run every failing-example command before saving and paste what it printed
   (M4.81's brief quoted one that died). A coverage-gap claim quotes the mutation
   that survives, run in `/tmp/autonomics/<checkout>/worktrees/brief-<ID>` (removed after). M6.39's premise was
   already pinned, M6.33 named 6 of 22 changed PNGs, M6.21's contrast math was wrong: none came from a command.
7. Write the brief from the template below. Never write "see the spec", "as discussed" or "the usual approach": copy
   the needed sentence in. Commit plan areas come from `AREAS` in `tools/check.py`; `save-brief` refuses others.

## Template
```markdown
# <ID>: <title>
Source: <registry row | spec path | issue text | commit>   Base: <git rev-parse HEAD when written>
Tier: <T0 | T1 | T2>

## Goal
<two sentences: what the user gets>

## Diagnosis
<what the code does today, with path:line; what would falsify this diagnosis>

## Failing example
<command>  →  today: <output>  →  after: <output>      (at least one; the implementer re-runs it at BASE first;
a Python one uses `.venv/bin/python -m unittest discover -s tools/tests -k <Name>` or `make test-py`, run before saving)

## Done when
- [ ] <command> prints <expected>              (every spec "Done when" item, literally)
- [ ] [item <n>] <command> prints <expected>   (one line per folded item, `make show ID=…` lists them; start-task
      and end-task refuse a brief missing one)
- [ ] a test that fails on Base and passes after (named, with its project): the implementer's red first
- [ ] Falsifier experiment (its scratch worktree only): <what to undo or mutate, which test must go red>; never
      called a "red proof", which reads as the implementer's step
- [ ] SPA brief: `make visual` green; the routes and modals that render the changed component, found with
      `grep -n '<route or component>' src/Autonomics/ClientApp/visual/*.spec.ts` over all three specs (pages,
      scenarios, interactions), and why their shots change. Every shot of those routes may change; never "any other
      changed PNG is a bug". "none" if no shot changes. Not a manual "check at 375 and 1280 px"
- [ ] SPA forms/editors or `form.ts`: name a test for every added client-side validation branch (empty, non-finite,
      integer, submit guard, error display, border/help copy, empty-state hint) and every server `400` field-path
      mapping branch (`splitProblem`)
- [ ] Snapshotted GET response DTO: run
      `dotnet test --project src/Autonomics.ComponentTests --filter-class '*ApiGoldenSnapshotTests*'`
      (same rule for `ExportComponentTests.cs` Markdown baselines)
- [ ] `make check` then `make check-task` green

## Scope
Touch: `<path from the repo root>`, … (1–4 core files or one new project, plus any toolchain-forced files: new types,
extracted `.ts` modules, mock/fixture/count-pin updates, `private` → `internal` reuse, golden baselines).
Do not touch: <files/areas>.  Reuse: <existing helpers>.
Searched: `git grep -n <helper> -- <folder>` (each file it finds is named above: reused, or why not).
Existing tests on this path: <list>.

## Contracts
Wire contract (DTOs, wireContract.json), DB schema (new migration?), tool stdout/exit codes, API routes:
unchanged | changes: <what and why>

## Known traps
<the ones that apply, from the list below, plus task-specific ones>

## Decisions for the user
<none | each open design question with 2 options and a recommendation>

## Commit plan
<area>: <subject> — one commit per logical step, each green under `make check`; include a golden re-accept step when a
snapshotted GET response DTO or Markdown export baseline changes.
```

## Known traps (this project's inheritance; put the relevant ones in every brief)
- macOS BSD grep has no `-P`: a gate written with `grep -P` exits 2 and reports clean on every input. Use `-E`.
- zsh does not word-split unquoted `$var`: a script that needs splitting is a `#!/bin/bash` file run with `bash`.
- C# test files indented with spaces break the build (IDE0055): tabs everywhere, test projects included.
- Red-first C# recipes must compile under `TreatWarningsAsErrors=true` and `AnalysisMode=All` (`Directory.Build.props`):
  never prescribe a never-read field (`IDE0052`, `.editorconfig:469-470`) or unreferenced local.
- `SA1402` (one type per file, `Directory.Build.props:18`): any new C# type gets its own `<TypeName>.cs` `(new)` file in
  `Touch:`, never appended to an existing type's file.
- `react-refresh/only-export-components` (`src/Autonomics/ClientApp/eslint.config.js:12`): non-component helpers go in a
  sibling `.ts` `(new)` module in `Touch:`, never exported from a `.tsx` component file.
- Test mock maps, required-field fixture ripples, count pins, and `private` → `internal` reuse targets must all be
  listed in `Touch:` after grepping both `'*Tests*'` and `src/Autonomics/ClientApp/src/`.
- SPA forms/editors or `form.ts`: every added client-side validation branch (empty, non-finite, integer, submit guard,
  error display, border/help copy, empty-state hint) and every server `400` field-path mapping branch (`splitProblem`)
  needs a named test.
- Changing a snapshotted GET response DTO breaks `ApiGoldenSnapshotTests` (`ApiGoldenSnapshotTests.cs:67-74`): list
  the baseline JSON path in `Touch:`, run `--filter-class '*ApiGoldenSnapshotTests*'`, and plan a golden re-accept step
  (same rule for `ExportComponentTests.cs` and `Baselines/ExportMarkdown.md`).
- An inline `Version=` on a `PackageReference` fails restore (central package management); a new project not listed in
  `Autonomics.slnx` is silently left out of `make check`.
- A test that writes into the repository (snapshots, outputs): baselines are read-only, actual output goes to the temp
  dir and the failure prints the `cp` command to accept it.
- A `tools/` console app that lets the host log to stdout, or returns 0 after a failure (`await host.RunAsync()` drops
  the hosted service's result).
- POC traps never to port: the hard-coded `MAX_HR = 185` (zones come from versioned `hr_zone_profiles`); run types from
  activity-name substrings (rules live in `app_settings`); Garmin `recoveryTime` read as hours (it is minutes);
  first-row-per-day FitIndex readings (keep every timestamped reading); a partial day frozen forever (the rolling
  re-fetch window); `datetime.today()` everywhere (inject `TimeProvider`).
- `jsonb` reorders keys and drops formatting: a byte-identical file round-trip needs the canonical writer documented in
  `docs/architecture/DATA-MODEL.md`, not the payload's original bytes.
- A test that cannot fail (asserting the absence of a string nothing prints; comparing a value with itself).
- A behaviour change not reported, or a doc comment edited to match it silently.
- Real names, e-mail addresses, GPS points or tokens in a fixture, a log line or a brief.
- A function-local import to dodge an import cycle: fix the layering instead. A brief never asks for a test-only
  member (a counter, signal or wait only tests call): `make check` refuses it (`test-seam`, DECISIONS 64); a test
  that needs one is a design question under Decisions for the user.
- Console output checked only at the default width (check a narrow and a wide `COLUMNS`), and a number quoted from a
  different run than the one the report shows.
- A dependency that was cancelled: say whether this task still needs what the cancelled task would have provided, and
  either build that part here or ask under Decisions.

## Decisions
If "Decisions for the user" is not `none`, the brief is the whole deliverable: print the questions and stop. Agents do
not make design calls the user has not made.
