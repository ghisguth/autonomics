# M5.3 — falsifier

## Round 1 — 84f8a6dd (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the scratch worktree `worktrees/falsify-M5.3` (at 84f8a6dd) I made one edit at a time, ran
`python -m unittest test_compose` and restored the file before the next edit. Each edit was expected to turn a named
test red; all six mutations the brief requires did. (1) The day CronJob manifest went from
`0 9,12,15,17,19,21,23` to `0 9,12,15,17,19,21`: `test_crontab_schedules_equal_the_cronjob_manifests_each_once` failed.
(2) Crontab `30 5,6,7` changed to `45 5,6,7`: the same test failed. (3) A literal `Password=postgres` in the app's
blobs connection string: `test_every_connection_value_carries_the_password_variable` failed. (4) `image: autonomics.example/x`
added on overlay `mock-garmin`: `test_no_compose_file_names_an_omen_image` and
`test_overlay_builds_mock_garmin_without_a_published_port` failed. (5) The `!.env.example` line removed:
`test_git_ignores_env_but_not_env_example` failed. (6) Overlay `Garmin__BaseUrls__Sso: https://sso.garmin.com`:
`test_overlay_runs_development_against_the_mock_and_never_garmin_com` failed. My own extra edit: I removed
`&& [[ $$status == *' 200 '* ]]` from the app healthcheck. I expected it to stay green because the brief asks only that
the healthcheck name readyz, and all 17 tests passed (see Observations).
### Findings
none
### Done-when
- test_compose.py asserts every listed item. Met: 17 tests OK at 84f8a6dd. I checked each bullet against an assertion
  (glob finds exactly 2 files; TZ equals Calendar__TimeZone; trigger-sync has the route, token header and
  `--max-time 60`; the migration commands equal the Jobs' args; the postgres image equals the local deployment's; no
  `prodserver.` image; build contexts and Dockerfiles; password variable; the variables match `.env.example` with the
  secrets empty; base is Production and the overlay is Development with mock URLs; readyz; depends_on conditions;
  check-ignore). The six mutations above each went red.
- compose-proof.sh. Met by reading the code: `#!/usr/bin/env bash`, `set -euo pipefail`, re-execs under
  `resource-lock.sh local-cluster` as `sync-e2e.sh:13` does, exit 2 for a missing tool, temp env in `mktemp -d`, project
  `-p autonomics-proof`, a trap that runs `down -v --remove-orphans`, and steps 1 to 7 as the brief lists them. I did
  not re-run it (docker is limited to the proof script, and it takes minutes and the local-cluster lock). I accept the
  implementer's claimed exit 0, but the report must show the full output.
- compose-up / compose-down with a filled .env. Claimed: readyz 200 on 8080 and the volume survived. Not re-run (it
  deploys). The report must name the commands.
- DOCKER.md. Met: it covers the stack as an alternative with production on k3s, prerequisites, first run, mock mode
  (and that the two stacks share ports), zone and schedule, seeding, backups by hand with
  `docker compose exec -T postgres pg_dump`, upgrades, what it lacks (TLS, OTel collector, backup CronJob) and the
  proof. LOCAL-DEV.md Prerequisites gets one pointer line. GARMIN.md §4 gets the sentence about the crontab and the
  test lock.
- `git diff --stat 97987df.. -- deploy src` prints nothing. Met in intent: `git diff --stat ecef0de..HEAD -- deploy src`
  is empty. Taken literally from 97987df, the command lists 20 src files. They are commits that landed on main between
  the brief's base and the task BASE (`git diff --stat 97987df ecef0de -- deploy src` gives the same 20 files), not this
  lane. The rest of the do-not-touch list (db/, the MockGarmin Dockerfile, resource-lock.sh, PROJECT.md, check.py,
  check.toml) is also untouched. `git ls-files '*compose*'` lists only the new files.
- `make check` green. Claimed, not redone. `make check-task` comes after this round.
- Failing example: `git check-ignore -v .env.example` prints nothing, exit 1. Met.
### Observations
- The app healthcheck's ` 200 ` status test is not locked by any unit test (my extra edit survived). The brief asks only
  that the healthcheck name readyz, and `up --wait` in the proof exercises it live, so this is informational.
- DOCKER.md gives the wipe as `docker compose down --volumes`, which reaches only the `autonomics` project. Wiping the
  mock volume needs the overlay files (or `-p autonomics-mock`). A half-line in Mock mode would say so.
- `crontab_lines()` checks `startswith("#")` on the raw line, so an indented comment would be counted as a job. No such
  line exists today.
- No images were added (`git diff --stat` lists no PNG).
### Not reviewed
The live runs (`make compose-proof`, `make compose-up` / `compose-down`) were not repeated because docker is limited to
the proof script and they take the lock. compose-seed was not executed.
