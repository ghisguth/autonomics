# M0.24 — falsifier

## Round 1 — e0f7b3a (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree I mutated each fix in turn and ran `BackupSafetyTests`: dropped `-mmin +60`
(red), changed it to `-mmin +0` (red), raised the guard's awk threshold to `> 5` (red), removed the guard line from
the `db-backup` recipe (red), and replaced the guard's `&&` with `;` (stayed green, see Observations). Then I ran the
real `make db-backup CTX_PROD=fake-ctx` with a logging stub `kubectl` first on PATH and `LOCK_ROOT` in /tmp. With an
active `postgres-backup-29123 1` Job it printed `REFUSED: ...`, make exited 2, and only `get jobs` was called. With
no active Job it went on to delete/create/wait/logs. When `get jobs` failed (stub exit 1) it exited non-zero
before any `create`, so it fails closed. The new tests at BASE: 3 FAIL + 1 ERROR, which matches the claim.
### Findings
none
### Done-when
- Red test first, `-mmin +60` — met: the regex test fails at BASE (0f45ecc with the new test file) and fails with
  `-mmin` removed or set to `+0`. The cronjob line is
  `find ... -name '*.dump.partial' -mmin +60 -type f -print -delete`.
- `make db-backup` refuses with a message and a non-zero exit while a backup Job is active — met: the guard tests use
  a stubbed kubectl, and the end-to-end stub run of the real make target above gave exit 2 and the REFUSED message
  on stderr, with no `delete`/`create` call. The check is read-only (`kubectl get jobs -o jsonpath`). Run read-only
  against rancher-desktop it exits 0 (no jobs).
- BACKUP-RESTORE.md states the same-disk risk and names M3.9 — met: the "Same-disk risk" paragraph names both paths
  and says one disk failure loses both. M3.9 in the registry is "Off-host copy of the nightly backups".
- `make check`, check-task, report, end-task — still with the implementer (not run by the falsifier).
- Scope: the diff touches only Makefile, the backup cronjob, the new guard script, BACKUP-RESTORE.md and
  test_manifests.py. That matches the brief.
### Observations
- `test_make_db_backup_runs_the_guard_before_creating_the_job` checks only order. It would stay green if the guard's
  `&&` became `;` (I tested this), and then the refusal would no longer block the run. A stricter assertion would be
  `backup-guard.sh $(CTX_PROD) &&`. The code is correct today, so this is informational.
- A race remains between the guard and `create job`: a nightly run that starts in that window is not caught. It is
  harmless now, because `-mmin +60` keeps either run from sweeping the other's fresh partial.
### Not reviewed
- Real kubectl jsonpath output on a cluster with an active Job: no Jobs were present on rancher-desktop, and prod was
  not touched.
