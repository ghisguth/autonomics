# M5.5 — falsifier

## Round 1 — 42588ef6 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I ran `make -n db-seed` and fed the printed seeder command to the Seeder; I expected `seed --connection`
and the dry run to start; it fails with `Unknown command 'seed--connection'` rc=1. All four of db-seed, blob-seed,
db-sync and blob-sync lost the space before `--connection`. Second mutation: in my worktree I changed `server_accepts`
to `psql -h 127.0.0.1` (loopback, which is trust) and ran DbSecretScriptTests; I expected red; all 11 pass.
### Findings
1. Makefile lines 236, 240, 244, 248 read `$(SEEDER) seed--connection`, `blobs-seed--connection`, `sync--connection`,
   `blobs-sync--connection`: the four data targets are broken on every TARGET. The space was lost when `pg_env` was
   prepended. — `PGPASSWORD=test-pw-123 make -n db-seed DRY_RUN=1` prints `-- seed--connection '…'`; running that
   command gives `Unknown command 'seed--connection'.` rc=1 — smallest fix: restore the space on the four lines, and
   make `test_data_targets_and_dev_server_take_pgpassword_from_the_secret` assert the full seeder verb plus
   ` --connection ` (for example `f"-- {verb} --connection '"` per target) so the plan's command is checked, not only
   the prefix.
2. `update` does not enforce rotation order when no ready Postgres pod exists: `server_accepts` returns 0 when
   `server_ip` is empty, so `update` writes both Secrets and restarts the app with an unverified value. On prod (PVC,
   password kept by the data directory) a Postgres pod that is restarting or not ready at that moment lets a value that
   was never set by ALTER ROLE through, and the next Postgres start keeps the old password while the app uses the new
   one. The brief says `update` checks the value against the server, "otherwise it refuses". — read `db-secret.sh:59-62`
   and `:151`; no test covers `update` with no `POD_IP` — smallest fix: in `update`, refuse (exit 1, name the runbook)
   when `server_ip` is empty; add a stub test for it.
3. (tests) Nothing proves the server check goes over the pod IP. `test_check_passes_…_over_the_pod_ip` only asserts the
   IP is the last argv word of `kubectl exec`; the inner `psql -h "$1"` can be changed to `-h 127.0.0.1` and every test
   stays green (mutation above). — smallest fix: have the stub `exec` branch capture the `bash -c` script and assert
   it contains `psql -h "$1"` (or run the script body with a stub `psql` that records its `-h` argument and assert
   `-h 10.1.2.3`).
### Done-when
- Failing example prints nothing; second grep shows `valueFrom` twice — met: `git grep -cE …` rc=1 with no output;
  `git grep -n -A1 'name: POSTGRES_PASSWORD' -- deploy` shows `valueFrom` in local and prod.
- Docker proof — claimed by the implementer (dbmate right rc=0 / wrong rc=2, Seeder mock-clean right rc=0 / wrong rc=1,
  over the bridge IP since loopback is trust); not re-run by me (no throwaway containers in this round). Must be quoted
  in the report.
- Render proof — met: I re-rendered HEAD into `/tmp/autonomics/Autonomics/m55-falsify-head`; `diff -rq` against
  `m55-rp-base` lists only {local,prod}-{autonomics,config,migration,storage}; prod-storage diff is the
  POSTGRES_PASSWORD valueFrom, the removed ConfigMap PGPASSWORD and the pg-dump env; storage-volume, mock-garmin and
  verify are identical.
- New tests fail at Base, pass at HEAD — partly: 106 pass at HEAD in my worktree; but the data-target test passes
  while the targets are broken (finding 1) and the pod-IP check is unproven (finding 3).
- Existing tests adjusted (ProdModeFromContextTests copies db-secret.sh, stub answers the Secret query) — met.
- `make check` / `make check-task` green — not run by me (after GO).
- Local switch — pending, the orchestrator's after `make land`.
- Brief Goal "every consumer reads it: … the data targets" — NOT met while the four data targets cannot run at all
  (finding 1).
### Observations
- `password` reads only `autonomics-storage`; fine because `check` enforces equality, but a missing `autonomics` copy
  is not reported by the data targets.
- `initialize-storage` with `--no-server` is sound for the emptyDir local Postgres (the switch must work while the old
  pod still has the image default); prod keeps the server check, which is right for the PVC.
- `pg_env` capture (`pw=$$(…) || exit 1`, existing PGPASSWORD wins) behaves as claimed in `make -n`; no argv leak of
  the value in `write_secrets`, `server_accepts` or the Makefile.
### Not reviewed
Docker proof re-run; C# unit tests touching `CommandLineArgumentParser` and the Development settings (left to
`make check-task`).

## Round 2 — 0d5f27fa (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied my round-1 loopback mutation (`psql -h "$1"` to `psql -h 127.0.0.1` in `db-secret.sh`)
and ran DbSecretScriptTests; I expected red; `test_check_passes_…_over_the_pod_ip` failed on
`assertIn('psql -h "$1"', exec_call)`. I neutered the new `update` guard (`if [[ -z $(server_ip) ]]` to `if false`);
`test_update_writes_nothing_…` failed (`1 != 0`). I removed the space again in `blobs-sync --connection`;
`test_data_targets_and_dev_server_…` failed for `blob-sync`. Each file restored with `git restore`, tree clean.
### Findings
none.
### Done-when
- Round-1 finding 1 (data targets) — fixed: the four lines read `<verb> --connection`; the Seeder command
  `seed --connection '…' --dry-run` now gets past parsing to `No archive at …` (my worktree has no `data/`), where
  round 1 stopped at `Unknown command 'seed--connection'`.
- Round-1 finding 2 (`update` without a ready pod) — fixed: refuses with exit 1, no `create secret`, no rollout; the
  stub test with no `POD_IP` proves it and goes red when the guard is removed.
- Round-1 finding 3 (pod-IP dial unproven) — fixed: the loopback mutation now fails the test.
- Full suite: `.venv/bin/python -m unittest discover -s tools/tests -p test_manifests.py` gives 106 tests OK at
  0d5f27fa.
- Other round-1 items unchanged since (failing example, render proof, existing tests); `make check` and
  `make check-task` are the implementer's next steps. The docker proof must still be quoted in the report, and the
  local switch stays pending for the orchestrator.
### Observations
- `test_manifests.py:714` leaves a file handle open (`open(self.calls).read()` inline) and emits a ResourceWarning.
  This line is not part of the M5.5 diff.
### Not reviewed
I did not re-run the docker proof.
