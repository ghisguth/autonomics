# M4.9 — falsifier

## Round 1 — 41ada68d (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M4.9 I made 11 mutations and ran MilestoneExitTest + SubjectTest after each. 10
went red: write the exit to the wrong row (added and replaced), commit the stray file too, drop the done refusal, drop
the strip, drop the same-text refusal, drop `save`, widen SUBJECT to `task([^)]*)` or `task(M\d*)`, revert SUBJECT to
BASE, drop the old text from the note. One survived: removing `milestone-exit` from `WRITES` (the lock). With BASE's
arg.py/check.py the new tests fail (2 errors, 1 failure). In a throwaway clone at 41ada68d I ran the brief's M3
command with a stray untracked file. It committed `task(M3): exit changed` with only the registry; `arg.py check` gave
ok; a rerun was refused with "already"; `show M4.9` still worked. `grep 'fires in a drill'` still printed line 33 (see
Finding 1).
### Findings
1. The brief contradicts itself, so one Done-when command can never print nothing. The note must keep the old exit
   (`was '<old>': <why>`), and the old M3 exit contains "fires in a drill". After the M3 run,
   `grep -n 'fires in a drill' docs/features/registry.yaml` prints the note line. The exit field itself is clean. This
   is not an implementation defect, and the step runs on main after landing. Smallest fix: when main runs the step,
   check the exit field instead, e.g.
   a yaml read of M3's `exit` (`yaml.safe_load` of `docs/features/registry.yaml`, the milestone with id `M3`).
   [Orchestrator: a one-line python -c command was shortened here; it was 151 columns, over the 120 limit.]
   The report should record that the grep line it prints is the note.
### Done-when
- Red tests MilestoneExitTest (whole-structure compare, header, subject, single-file commit, check ok, all five
  refusals with HEAD and tree unchanged) — met: they fail with BASE arg.py and pass at 41ada68d. Mutations above.
- SubjectTest: `task(M3): exit changed` passes; `task(M3,M1.2): x` and `task(M): x` fail — met: they fail at BASE, and
  the widening mutations go red.
- Usage docstring, README table row, AGENTS.md list — met: `git diff b4709ef` shows all three. `arg.py --help` lists
  `milestone-exit`.
- M3 registry write — deferred to main by instruction. Dry run in a clone works, apart from Finding 1's grep.
- ROADMAP M3 Exit reads exactly the brief text; Scope says the dashboard and alerts moved to M4.8 — met (diff).
- `make check` / `make check-task` — not re-run here (`check-task` is the implementer's, after the stamp).
### Observations
- No test covers the `WRITES` entry: dropping `milestone-exit` from `WRITES` keeps every test green. The brief
  listed the lock as a trap, not a Done-when item.
- The ROADMAP Scope edit also drops "Decide where Autonomics' Grafana dashboards are provisioned". This follows from
  the dashboard moving, but the brief said "nothing else". If the decision should stay visible, carry it into M4.8.
- AGENTS.md reflowed the whole paragraph to add one word.
### Not reviewed
`make check` in the lane (taken from the claim); the full tools/tests suite (only the two affected classes were run).
