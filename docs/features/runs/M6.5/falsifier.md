# M6.5 — falsifier

## Round 1 — 4b563ad1 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M6.5` I deleted the line `umask 077` from `deploy/scripts/backup-pull.sh` with the
Edit tool and ran `-k BackupPull`; I expected the behavioural test to go red, not only the text test; both failed
(`test_the_folder_and_the_dumps_are_owner_only_even_under_a_loose_umask`: `448 != 493`, the stamp folder came out 755;
`test_the_script_sets_umask_077_before_it_creates_anything`: line not found). Restored: 15 OK. Then I deleted
`chmod 700 "${dir}"`: both failed again (the pre-existing 755 folder stayed 755: `448 != 493`; the text test: chmod not
found). Restored: 15 OK, `git status --porcelain` empty.
### Findings
none
### Done-when
- Python test fails at BASE, passes after (umask 077 before anything is created, folder chmod 700) — met: both new
  tests go red with either line removed and green with both present
  (`python -m unittest discover -s tools/tests -p test_manifests.py -k BackupPull`: 15 tests OK at HEAD).
  The behavioural test runs the script under umask 022 with a pre-existing 755 folder and checks folder 700, stamp
  folder 700, every file 600.
- Falsifier removes the umask line: test fails, restored passes — met: see Experiment.
- `make check` GREEN — taken from the claim (not re-run; the falsifier does not run the gate).
### Observations
- The chmod sits before the up-to-date check, so an existing 755 folder is tightened on an up-to-date run too; no test
  covers that path (the behavioural test always pulls fresh). Moving the chmod into the pull branch would still pass
  the text test. Informational: the code is right today.
- The `pg_restore --list` step bind-mounts the now-700 folder into a container: a probe
  (`docker run --rm -v <700 dir>:/d:ro postgres:17 cat /d/sub/f` on a 600 file) read it fine on Rancher Desktop,
  so the tighter modes do not break the verification step.
- Scope matches the brief: only the three listed files changed; the doc sentence is in "Off-host copy".
### Not reviewed
Not run against production (forbidden by the brief) or a full local run of the script against Rancher Desktop.
