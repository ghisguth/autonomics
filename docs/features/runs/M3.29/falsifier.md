# M3.29 — falsifier

## Round 1 — b0652073 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I added `assertEqual(<subject of HEAD~2>, "PROBE")` under the renamed comment in
`test_a_start_end_cycle_at_one_lane_changes_the_registry_as_before` (falsify worktree) and ran that test; I expected
the failure to print the real subject; it printed `'task(M0.2): brief' != 'PROBE'`, so the new comment names HEAD~2
correctly. Restored, then I put the old hint text `(commits the brief + registry, records BASE)` back into
`start_stage` and ran `test_arg`; I expected the golden test to fail;
`NextGoldenTest.test_next_asks_the_architect_for_a_missing_brief` failed on `next-brief.txt`
(153 others OK), so the golden edit is required and locks the new text. Restored; the worktree is clean.

### Findings
none

### Done-when
- Grep prints nothing — met: `git grep -n -E 'commit brief \+ registry|commits the brief \+ registry' -- tools Makefile`
  in the lane printed nothing (exit 1). A whole-tree grep finds the phrase only in historical briefs, reports, runs
  and the registry note.
- Test comment names HEAD~2 correctly — met: the probe experiment above shows HEAD~2 is `task(M0.2): brief`, the
  save-brief commit made by `open_batch`, before `task(M0.2): started` and `db: schema`.
- `tools/arg.py` and `Makefile` diff touches only string literals and comments; `test_arg.py` only that comment — met:
  `git diff 54dd81f..HEAD` shows one usage-docstring line and one string literal in `tools/arg.py`, one help comment
  in `Makefile`, one comment in `test_arg.py`.
- `test_arg.py` passes; `make check` GREEN — unit suite met: 154 tests ran in my worktree at HEAD (with the restored
  text the golden passes; it fails only with the old text). `make check` taken from the claim, not re-run here.
- `tests-changed` — wording only; the claim reports the gate GREEN under the current profile.

### Observations
- `tools/tests/golden/next-brief.txt` is a fourth file outside the brief's Scope; it is the golden fixture locked to the
  hint string, so the change cannot land without it. Not scope creep.
- The Makefile help line is 119 columns, in line with its neighbours (several are longer).
- Out of scope per the brief and still stale: `.claude/skills/arg-implement/SKILL.md` wording about start-task.

### Not reviewed
`make check` not re-run (claimed GREEN by the implementer).
