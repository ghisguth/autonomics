# M6.1 — falsifier

## Round 1 — 1d599a7 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made four single-line mutations in `worktrees/falsify-M6.1`, each followed by
`python -m unittest test_manifests` and a `git restore`: (1) removed `scaled=0` in the exit-3 branch of
`db-restore.sh`; I expected the app to be scaled back up and the after-DROP tests to go red: 3 failures (both subtests
of `..._leaves_the_app_down` and `..._removes_the_staged_file`). (2) removed `|| fatal_after_drop "CREATE DATABASE"`
in `pg-restore.sh`; I expected the CREATE subtest to see exit 1: `[CREATE_RC] 1 != 3`, only that subtest red.
(3) widened the branch to `restore_rc -ne 0` (app down on any failure); I expected the passes-at-base guard to catch
it: `..._failure_before_drop_still_starts_the_app_again` errored. (4) set `scaled=1` in the deployment-missing `else`
branch; I expected cleanup to scale a missing app: `..._without_the_app_deployment_skips_the_scale` failed, the call
list showing `scale --replicas=1` and `rollout status` after the exec. Unmutated: `Ran 111 tests OK`.
### Findings
none
### Done-when
- Missing deployment: no scale, exec runs, exit 0, info line — met: new DbRestore test; mutation 4 shows it bites.
- Exec exit 3: no `--replicas=1`/`rollout status`, target, "stays down", by-hand command, CronJob resumed, stage
  removed, exit 3, both databases — met: two new tests (subtests per target, FROM= stage test); mutation 1 red.
- Renamed before-DROP test, pods-did-not-stop test unchanged — met: diff shows rename only; mutation 3 red.
- PgRestore DROP/CREATE/pg_restore exit 3 with "empty or partial" — met: subtest per step; mutation 2 red on CREATE.
- CronJob `restore-from-*` sweep, regex test — met: line in the container script (not a comment), regex pins it.
- BACKUP-RESTORE.md: disk-loss order with migrate-prod and deploy-prod (check-batch or WHY), Restore bullet,
  header, killed-restore sweep and lost-exec residual, steps list — met: all present in `git diff 94719bd -- docs`.
- Fail at Base, `make check` green — taken from the claim (6 red at Base); not re-run, every new test went red under a
  targeted mutation above. `make check-task` is the implementer's next step.
### Observations
- The existence check discards stderr like `db-secret.sh:162`: a transient `get deploy` error (not NotFound) would
  skip stopping a running app during a live restore. Earlier calls on the same context already succeeded, so it is
  unlikely; per the brief's prescribed reuse.
- Exit 3 with no deployment prints no db-restore message beyond pg-restore's own FATAL line; harmless (nothing to
  keep down).
- The three planned deploy commits were folded into one (tests share a file); subject fits the area rule.
### Not reviewed
The real Postgres/kubectl paths (no cluster rehearsal, as the brief says); the Base-red run itself.
