# M4.91 — falsifier

## Round 1 — 1c791581 (first pass)
**CODE:** n/a (T1)
**Class:** ->
**TASK:** GO
**Experiment:** I repeated the live probe myself from a scratch worktree of HEAD, both arms, under the
amended criterion; I expected the green child to show `xhigh` with no `parentEffortCeiling` and the red
child (overlay verified `true` first) to show `parentEffortCeiling: "low"` in `session_init`; both happened.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `omp config get task.capEffortAtParent` in scratch worktree at HEAD | Done-when 1 | caught: printed `false`; BASE file has no `capEffortAtParent` line (default `true`) |
| E2 | Green probe: `omp -p --thinking low`, `arg-brief`, no overlay | Done-when 2(a) | caught: child `MaleShark.jsonl:4` `xhigh`; `session_init` line 5; zero `parentEffortCeiling` |
| E3 | `omp config get --config overlay.yml task.capEffortAtParent` | Done-when 2(b) | caught: printed `true` before the red probe ran |
| E4 | Red probe: as E2 plus `--config overlay.yml` | Done-when 2(b) | caught: child `MarvellousCanid.jsonl:5` `session_init` has `"parentEffortCeiling":"low"`; line 4 `xhigh` (not criterion) |
| E5 | `git diff 50c175cf` full + agent `thinking-level` grep | Done-when 3, 4; Scope | caught: only the two files changed; setting before `enableEffort`, B020 commentary replaced; README names `task.capEffortAtParent`; cited levels match agents |
### Findings
none
### Outside the change
none
### Done-when
- `omp config get task.capEffortAtParent` prints `false` in the lane — met: scratch at `1c791581` printed
  `false`; BASE `50c175cf` `.omp/config.yml` has no such setting
- Live probe, red and green, quoted with file and line (amended criterion) — met: green
  `MaleShark.jsonl:4` `xhigh`, `session_init` line 5, no `parentEffortCeiling`; red overlay verified
  `true`, `MarvellousCanid.jsonl:5` `session_init` has `"parentEffortCeiling":"low"`
- `.omp/config.yml`: setting added before `enableEffort`, cap commentary rewritten — met: diff E5
- `docs/features/README.md:148-150`: keep `omp --thinking xhigh`, drop cap reason, name
  `task.capEffortAtParent` — met: diff E5
- Falsifier TASK pass repeats probe 2 itself, both arms, naming session files and lines — met: E2–E4
- `make check` green per commit (lane mode: `make check-task` on main after `make land`) — pending:
  check-task after landing
### Observations
none
### Not reviewed
`make check` not re-run (implementer reported green in the lane; T1, config/comment-only diff).
