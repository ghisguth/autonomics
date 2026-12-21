# M4.87,M4.84 — falsifier

## Round 1 — 5cb903f0 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M4.87):** GO
**TASK (M4.84):** GO
**Experiment:** I set each sync rule's threshold `params` to `[]`, then `[0, 1]`, then `[2]` in my scratch worktree and
dropped `real_casing` from `scratch_dir` and from `scratch_worktrees`'s root (and from the git-listed paths); I
expected every one to turn the new test red — the git-path unwrap to be equivalent; five went red with the exact
assertion, the unwrap stayed green because its input is already real-cased.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | stale evaluator `params: [0]` -> `[]` (yaml:41) | fix: deploy/grafana/alerting/autonomics.yaml:41 | caught: red, `1 != 0 : autonomics-sync-stale` — the red-at-BASE proof |
| E2 | failing evaluator `params: [0]` -> `[]`, stale `[0]` (yaml:81) | fix: deploy/grafana/alerting/autonomics.yaml:81 | caught: red, `1 != 0 : autonomics-sync-failing` — the loop reads both rules |
| E3 | failing `params` -> `[0, 1]` (yaml:81) | fix: deploy/grafana/alerting/autonomics.yaml:81 | caught: red, `1 != 2 : autonomics-sync-failing` |
| E4 | failing `params` -> `[2]`, the brief's trap (yaml:81) | fix: deploy/grafana/alerting/autonomics.yaml:81 | caught: red at test_manifests.py:1433, `0 != 2` — the sync zero-assert fires |
| E5 | dropped `real_casing` from `scratch_dir` (arg.py:1853) | fix: tools/arg.py:1853 | caught: `test_scratch_dir_returns_the_on_disk_casing` red, `checkout` != `Checkout` |
| E6 | dropped `real_casing` from `scratch_worktrees`'s root (arg.py:1816) | fix: tools/arg.py:1816 | caught: `test_scratch_worktrees_lists_..._exactly_once` red, alias-cased path listed |
| E7 | dropped `real_casing` from the git-listed paths (arg.py:1819) | fix: tools/arg.py:1819 | equivalent: the mocked git output is already real-cased (identity), and alias-cased output is re-added by the `listdir(root)` branch; all three scratch tests green under it |
| E8 | reducer `params: []` (yaml:44,84) — the file's other `params` lines | bug class: another arity-bearing config path in autonomics.yaml (M4.87) | equivalent: a threshold expression ignores reducer params (brief's trap), and the test cannot read them — HEAD is green while all four reducer lines are `[]` |
| E9 | `os.listdir(root)` join (arg.py:1820), left unwrapped | bug class: another alias-casing path into `scratch_worktrees` (M4.84) | equivalent: `root` is real-cased at :1816 and APFS `listdir` returns stored casing, so the join inherits it; E6 shows the root wrap is what the test pins |
### Findings
none
### Outside the change
none
### Done-when
M4.87:
- Both evaluators `type: gt` with `params: [0]`, rest byte-identical — met: `git diff --numstat e635720c..HEAD --`
  `deploy/grafana/alerting/autonomics.yaml` -> `2  2`; E1–E4 prove the test pins both.
- New test asserts threshold / other refId / gt|lt / one numeric param / 0 for the sync rules; red on Base — met:
  E1/E2 red on mutation; `make check`'s `tests-fail-at-base`: `3 new Python tests fail at BASE, 0 waived`.
- `-k GrafanaAlertRuleTests` prints `Ran 5 tests` and `OK` — met: ran in the lane at 5cb903f0:
  `Ran 5 tests in 0.008s`, `OK`, exit 0.
- yaml header and ARCHITECTURE "Observability" stay true — met: neither is in the diff; neither describes the
  threshold param (grep: only the ConfigMap/mount prose).
- Falsifier experiment (`[]` then `[0, 1]`) — met: E1–E3, red each time.
- `make check` then `make check-task` green — pending: `make check` met (lane at 5cb903f0: `check: GREEN`, C#/SPA
  steps skipped, nothing of theirs changed); `make check-task` runs after this GO.
M4.84:
- `ScratchPathTest` beside `LanePathTest` mirroring its setup, two tests red on Base green after — met: read both,
  the setup mirrors it (temp `Checkout` via alias, skip on case-sensitive fs, mocked `WORK_ROOT`/`workflow_root`);
  E5/E6 red; counted by `tests-fail-at-base`.
- `scratch_dir` and the root through `real_casing`, git-listed paths wrapped too — met: all three wraps in the diff;
  E5/E6 prove the first two, E7/E9 show the third is defence-in-depth (equivalent).
- The three `-k` commands print `OK` — met: ran in the lane: `Ran 2 tests ... OK`, `Ran 1 test ... OK` (2.470s),
  `Ran 1 test ... OK`, exit 0 each.
- Falsifier experiment (drop `real_casing` from `scratch_dir`, then the root) — met: E5/E6, red each time.
- `make check` then `make check-task` green — pending: same `make check` GREEN run; `make check-task` after this GO.
### Observations
- The M4.84 plan lists tests first; the implementer committed fix-then-test per the landed M4.81 precedent
  (99d0e9ce, b9053f10). I do not disagree: `tests-fail-at-base` proves red-at-BASE from the gate side, which is
  what the ordering exists to guarantee.
- `make check` in a detached-HEAD scratch worktree misreads BASE as the root commit and fails on pre-existing
  tools/check.py debt; the lane run (correct BASE marker) is green. An artifact of my worktree, not of this change.
### Not reviewed
- Live Grafana 10.2.0 build/eval: the brief forbids touching Grafana and records the architect's container
  reproduction, so none was run.
