# M5.19 — falsifier

## Round 1 — d1c844dd (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I put `COMPOSE_PROJECT_NAME=autonomics-two` in a throwaway `.env` next to copies of both compose files
and ran `docker compose -f docker-compose.yml -f docker-compose.mock.yml config`; I expected the mock stack to keep a
name of its own, as `.env.example` implies ("default autonomics, or autonomics-mock with MOCK=1"); it printed
`"name": "autonomics-two"` for the mock stack and for the real stack alike. I also removed `MOCK=1` from the stop
command in README.md line 55 of my worktree and re-ran `grep -n compose-down README.md`: it still printed line 55 with
`MOCK=1` (from `compose-up MOCK=1` on that line), so that Done-when grep passes with or without the fix; restored.
### Findings
1. Following the new second-copy advice merges the mock and real stacks of that copy into one project and one
   `postgres-data` volume. The `.env` variable overrides the `name: autonomics-mock` that `docker-compose.mock.yml`
   sets so that "mock rows ... never mix with real data". Neither `.env.example` nor DOCKER.md says this, and the
   `.env.example` comment suggests the reverse. —
   `docker compose -f docker-compose.yml -f docker-compose.mock.yml config --format json`
   with the variable in `.env` gives `autonomics-two` — smallest fix: one sentence in both
   files saying the variable also replaces the mock name, so that copy runs the mock with
   `COMPOSE_PROJECT_NAME=autonomics-two-mock make compose-up MOCK=1` (and the same for `compose-down`). I checked
   that a shell value overrides `.env`: the config prints `autonomics-two-mock`.
### Done-when
- `grep -n COMPOSE_PROJECT_NAME .env.example docs/infra/DOCKER.md` — met: `.env.example:18` and
  `docs/infra/DOCKER.md:28` (the claim says 27; the line is 28).
- `grep -n compose-down README.md` shows `MOCK=1` on the mock stop line — met: line 55 reads
  `Stop it with make compose-down MOCK=1`. Weak check: the grep also matches without the fix (see Experiment).
- `make check` GREEN — met: I ran it in the lane and got `check: GREEN`.
- 60 days of history — met: `SyncWindow.cs:15` `MaxDays = 60`. `Plan` with no earlier run and no raw day starts at
  `today.AddDays(1 - MaxDays)` and clamps every window to that earliest start, so "older days are not fetched" holds.
- ALTER USER through `docker compose exec postgres psql` — met in both files. The compose user is `postgres`, and the
  SQL is valid.
### Observations
- `.env.example` line 16 has 149 columns. The 120-column rule covers Markdown and Python only, so no gate fails, but
  every other line of the file wraps before 120.
- The psql command in DOCKER.md is plain `docker compose exec`, so it reaches the real stack only. The mock stack needs
  the `-f` overlay pair. It sits above "Mock mode", so this fits, but nothing says so.
- A second copy running at the same time as the first also needs its own `AUTONOMICS_HTTP_PORT` and
  `POSTGRES_HOST_PORT`, or the second `compose-up` fails on the ports. Neither file mentions this.
### Not reviewed
none

## Round 2 — 5333ab23 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** First I re-ran the round 1 experiment. With `COMPOSE_PROJECT_NAME=autonomics-two` in `.env`, the mock
config still prints `autonomics-two`. That is expected and now documented. The documented shell form
`COMPOSE_PROJECT_NAME=autonomics-two-mock` prints `autonomics-two-mock`, both with the mock overlay and without it.
So the stop command keeps working either way: `compose-down` without `MOCK=1` still targets that project, and
`--remove-orphans` takes `mock-garmin`. Then I changed the documented command in DOCKER.md of my worktree to
`COMPOSE_PROJECT_NAME=autonomics-two make compose-up MOCK=1` and ran its config for the mock and the real stack. I
expected one shared name, and both printed `autonomics-two`. That is the merge round 1 found, so the `-mock` suffix in
the docs is what prevents it. I restored the file.
### Findings
none
### Done-when
- `grep -n COMPOSE_PROJECT_NAME .env.example docs/infra/DOCKER.md` — met: `.env.example:18,20`,
  `docs/infra/DOCKER.md:28,31`.
- `grep -n compose-down README.md` shows `MOCK=1` on the mock stop line — met, unchanged since round 1 (line 55).
- `make check` GREEN — met: I ran it in the lane at 5333ab23 and got `check: GREEN`.
- Round 1 finding 1 (mock merged into the real volume) — fixed. Both files say the variable replaces the mock name
  and give the `autonomics-two-mock` form. Both also name the copy's own `AUTONOMICS_HTTP_PORT` and
  `POSTGRES_HOST_PORT`. No line in the three files exceeds 120 columns.
### Observations
- "stop it the same way with `make compose-down`" can be read with or without `MOCK=1`. Both readings work (see
  Experiment), so this needs no change.
### Not reviewed
none
