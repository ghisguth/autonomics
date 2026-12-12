# <ID>: <title>
Source: <registry row | spec path | issue text | commit>   Base: <git rev-parse HEAD when written>
Tier: <T0 | T1 | T2>   Repo: <git rev-parse --show-toplevel>

## Goal
<two sentences: what the user gets>

## Diagnosis
<what the code does today, with path:line; what would falsify this diagnosis>

## Failing example
<command>  →  today: <output>  →  after: <output>

## Done when
- [ ] <command> prints <expected>
- [ ] a test that fails on Base and passes after (named, with its project)
- [ ] `make check` then `make check-task` green

## Scope
Touch: `<path from the repo root>`, … (1–4 files or one new project).
Do not touch: <files/areas>.  Reuse: <existing helpers>.
Existing tests on this path: <list>.

## Contracts
Wire contract, DB schema, tool stdout/exit codes, API routes: unchanged | changes: <what and why>

## Known traps
<from the arg-brief list, plus task-specific ones>

## Decisions for the user
<none | each open question with 2 options and a recommendation>

## Commit plan
<area>: <subject>
