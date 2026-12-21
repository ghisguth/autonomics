# M4.90 — falsifier

## Round 1 — b66aa6ea (first pass)
**CODE:** n/a (T1)
**Class:** ->
**TASK:** GO
**Experiment:** I undid each production hunk in the scratch worktree (falsify-M4.90 at b66aa6ea) and ran the
matching test: batch-end's marker-base resolution, reopen's archivedRejections merge and rejection_findings' count
merge each went red exactly as the brief's failing example predicts (unexplained rerun accepted; KeyError on the
archive; "2 NO-GO round(s) but 0 recorded"), and probes on the paths the committed suite does not pin (marker-less
batch-end, archive-only rows, two reopens, never-rejected reopen) all behaved correctly at HEAD.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Revert `cmd_batch_end` base to registry-then-root (drop the marker leg) | Done-when 1, fix: tools/arg.py:2799 | caught: new batch test FAILED (exit 1), batch-end closed the unexplained rerun; restored |
| E2 | Delete the archivedRejections merge block in `cmd_reopen` | Done-when 2, fix: tools/arg.py:2388-2392 | caught: reopen test errored `KeyError: 'archivedRejections'`; restored |
| E3 | Revert `rejection_findings` to count `rejections` only | fix: tools/check.py:3632-3636 | caught: new test FAILED "2 NO-GO round(s) ... but 0 recorded"; restored |
| E4 | Drop the `or {}` default at the rewritten reopen line, then probe a never-rejected reopen | fix: tools/arg.py:2385 | caught: probe green at HEAD ("rejections were {}", no archive), TypeError under the mutation; committed suite stays green either way — the default leg is BASE logic moved, same exposure at bccc9b91; restored |
| E5 | Probe: remove the `batch-base` marker, RED log stamped at the registry base, batch-end | bug class: tools/arg.py:2799 | equivalent: probe passed — the fallback leg still finds and refuses the rerun (DECISIONS 59 fires without the marker) |
| E6 | Probe: archive-only row (no `rejections`), and archive over-reconciling 2 NO-GO rounds | bug class: tools/check.py:3633-3636 | equivalent: both probes passed — absent or larger archives reconcile, nothing re-demands `reject` |
| E7 | Probe: reject, fail, reopen, reject, fail, reopen on one row | bug class: tools/arg.py:2390-2391 | equivalent: probe passed — `archivedRejections` sums to `{"work": 2}` across reopens, caps fresh each time |
### Findings
none
### Outside the change
none
### Done-when
- [item 1] `cmd_batch_end` passes the `arg/batch-base` marker to `check.red_runs`, registry base then root as
  fallbacks — met: tools/arg.py:2799 reads the marker first (`check.read_arg` returns None when absent,
  tools/check.py:504) before `remove_arg` at the command's end; the marker-base test is green at HEAD, red under
  E1; E5 shows the fallback still fires; the env-rerun test now stamps at the marker base and still accepts the
  explained rerun (`... -m unittest discover -s tools/tests -k BatchTest` in scratch: Ran 8 tests ... OK).
- [item 2] reopen keeps pre-reopen counts in `archivedRejections` the caps ignore, `rejection_findings` counts
  them — met: `cmd_reject` (tools/arg.py:1643-1647) and the `rejected xN` cell (tools/arg.py:551) read only
  `rejections`, pinned by the updated test (`M0.2: 1 work NO-GOs (cap 2)`, no `rejected x` in status); the merge
  is additive (E7); new test green at HEAD, red under E2/E3; the pop-pinning test now asserts
  `archivedRejections == {'work': 1}` and the kept note (`-k ReopenTest` 3 OK, `-k RejectionTest` 6 OK).
- Falsifier experiment (scratch worktree only) — met: E1-E4, each undone hunk's test red then restored;
  `git -C /private/tmp/autonomics/autonomics/worktrees/falsify-M4.90 status --porcelain` empty after.
- `make check` green per commit — pending: `make check-task` runs on main after `make land` (lane mode, per the
  brief); the per-commit green is the implementer's claim, not re-run here. The four named Done-when commands
  were re-run at b66aa6ea in the scratch worktree (identical tree, clean): all exit 0.
### Observations
none
### Not reviewed
The full `make check` per commit (gate's job, not redone per the skill), and the real check-batch log-stamping
path end to end — the tests pin it at fixture level; `resolve_base(stored_name="batch-base")` is the brief's
verified diagnosis.
