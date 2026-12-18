# <ID>: <title>
Source: <registry row | spec path | issue text | commit>   Base: <git rev-parse HEAD when written>
Tier: <T0 | T1 | T2>

## Goal
<two sentences: what the user gets>

## Diagnosis
<what the code does today, with path:line; what would falsify this diagnosis>

## Failing example
<command>  →  today: <output>  →  after: <output>

## Done when
- [ ] <command> prints <expected>
- [ ] a test that fails on Base and passes after (named, with its project): the implementer's red first
- [ ] Falsifier experiment (its scratch worktree only): <what to undo or mutate, which test must go red>
- [ ] SPA brief: `make visual` green; the routes and modals that render the component
      (`grep -n` over all three `ClientApp/visual/*.spec.ts`) and why their shots change; every shot of them may change
- [ ] SPA forms/editors or `form.ts`: a test for every added validation branch (empty, non-finite, integer,
      submit guard, error display, border/help copy, empty-state hint) and every server `400` field-path mapping branch
- [ ] Snapshotted GET response DTO: `ApiGoldenSnapshotTests` filter green
      (`ExportComponentTests.cs` for Markdown export)
- [ ] `make check` then `make check-task` green

## Scope
Touch: `<path from the repo root>`, … (1–4 core files or one new project, plus toolchain-forced files: new types,
extracted `.ts` helpers, mock/fixture/count-pin files, `private` → `internal` reuse targets, golden baselines).
Do not touch: <files/areas>.  Reuse: <existing helpers>.
Searched: `git grep -n <helper> -- <folder>` (each file it finds is named above: reused, or why not).
Existing tests on this path: <list>.

## Contracts
Wire contract, DB schema, tool stdout/exit codes, API routes: unchanged | changes: <what and why>

## Known traps
<from the arg-brief list, plus task-specific ones>

## Decisions for the user
<none | each open question with 2 options and a recommendation>

## Commit plan
<area>: <subject> — include a golden re-accept step when a snapshotted GET response DTO or Markdown export changes
