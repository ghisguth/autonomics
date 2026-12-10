# M0.26 — falsifier

## Round 1 — 5f651fa4 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M0.26`, ran 3 mutations on `deploy/scripts/sync-e2e.sh` against
`test_manifests.py`:
(1) BASE `sync-e2e.sh` (`ec8950c6`) -> all 3 non-`passes-at-base` tests failed
(`test_retries_transient_login_timeout_until_connected`, `test_fails_after_five_transient_login_attempts`,
`test_resets_already_connected_state_and_retries_login`);
(2) removed `urn:autonomics:problem:garmin-not-configured` fast-fail ->
`test_fails_fast_on_not_configured_problem_without_retrying` failed;
(3) disabled `urn:autonomics:problem:garmin-already-connected` reset (`if false; then`) ->
`test_resets_already_connected_state_and_retries_login` failed (`AssertionError: 1 != 0`).
### Findings
none
### Done-when
- Red test first in `tools/tests/test_manifests.py` (`SyncE2EScriptTests`) + Amendment ProblemDetails coverage — met:
  all 5 new tests pass at HEAD (`Ran 32 tests in 3.280s / OK`), the 3 retry/reset tests fail on BASE `sync-e2e.sh`,
  and mutating each fast-fail/reset branch fails its corresponding test.
- `.venv/bin/python -m unittest tools.tests.test_manifests` passes — met (via
  `.venv/bin/python -m unittest discover -s tools/tests -p test_manifests.py`, `Ran 32 tests in 3.280s / OK`; invoking
  `tools.tests.test_manifests` directly fails with pre-existing `ModuleNotFoundError: No module named 'helpers'`).
- `bash deploy/scripts/sync-e2e.sh rancher-desktop` passes against the local Rancher Desktop cluster — claimed
  (`ok    sync run 17 succeeded (40 daily, 0 activities)`, exit 0); not re-run by falsifier (see Not reviewed).
- `make check` green — met: re-ran in lane worktree, `check: GREEN`.
- Scope (`deploy/scripts/sync-e2e.sh`, `tools/tests/test_manifests.py` only) — met (`git diff --stat ec8950c6`).
### Observations
- The Amendment's literal SQL snippet wrote `SET status = 'expired'`, whereas
  `db/migrations/20261209000600_garmin_auth_state.sql` enforces
  `status IN ('Connected', 'Expired', 'MfaPending', 'Failed')`
  and requires `access_token`, `refresh_token`, `client_id`, and `access_expires_at` to be `NULL` when
  `status <> 'Connected'`. The implementation's `SET status = 'Expired'` + NULL token columns matches the schema.
- Minor: on `urn:autonomics:problem:garmin-already-connected` at attempt 5, the script runs the `psql` reset before
  exiting the loop without another attempt; harmless since `login_status` (`409`) still triggers `fail`.
### Not reviewed
- Live-cluster execution of `bash deploy/scripts/sync-e2e.sh rancher-desktop` (not re-run by falsifier to avoid
  mutating the shared local cluster).
