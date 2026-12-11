# M1.53 — falsifier

## Round 1 — 2f043e79 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I tested the "same asset names mean the build is HEAD" link. I built the SPA with `vite build` in
worktrees/falsify-M1.53 at 2f043e79 and got `index-DAaHzyzk.js` / `index-bV-vfx1t.css`, byte-identical to what both
clusters serve (sha256 09ddc6cf… and a5bb27af… on localhost and autonomics.example). Then I changed one route label in
`src/shell/routes.ts` ("Summary" to "Summarx") and rebuilt: I expected a new JS hash and got `index-BJ5lAUTT.js`.
So the served name really does pin the production SPA to HEAD's source, and one changed byte would have shown up
(mutation reverted, worktree clean). I also re-ran `tools/poc_parity.py` (GET-only) against the local cluster: exit 0,
and its output is identical to R/parity.log apart from the header line.

### Findings
none blocking

### Done-when
- `make parity` exit 0 at HEAD, counts and explained differences quoted — met. My re-run gives exit 0 and the last line
  `compared 5130  match 4993  rounding 19  explained 118  unexplained 0`. Counting parity.log by section matches the
  report table: energy 0/44, runs 9/66, strength 3/8, scale 5/0, weekly 2/0. Every line is `rounding` or `explained`
  with a cause. mock-clean.log ends `command exited 0`, and its row counts (453 rows from 6 tables) match the report.
- Each M1 route on local and production at HEAD — met. The seven routes in routes.ts all return 200 on both hosts.
  The production `/api/summary` (2026-09-12..12-10) shows 34 runs, 375.02 km, 17 strength, 90/90 days, total load
  4089.8 and HRV 58.2. `/api/throttle` is green with "Z4/Z5 work cleared, 100% strength volume.", HRV 57.29 and
  threshold 48.62. All of this matches the report. Local numbers have moved since the report: a scheduled sync,
  sync_run 35 at 2026-12-11T07:00Z, put back the 440 daily rows and 2 activities that mock-clean removed. The non-mock
  local window (to 2026-11-20) still gives 25 runs, 257.45 km, 14 strength and load 2935.0, which matches the report.
- Builds named de7b6414 → b879fc66 → HEAD, reprocess counts "not supplied" — met (both in the Production section).
- No code change — met (`git diff --stat 2f043e79` is empty and the lane is clean). `make check` / `make check-task`
  are the implementer's job after the stamp.

### Observations
- The report's "What changed" still says "(production part pending the user's deploy of HEAD)", but the Production
  section now exists. That wording is out of date.
- The local cluster no longer matches the report's local table, because sync_run 35 re-added the mock rows after the
  evidence was taken. That is the scheduler, not this task's doing. The parity range ends 2026-11-18, so parity is
  unaffected (my re-run is identical).
- The report checked the 375 px layout on production only at desktop width. It says so itself.

### Not reviewed
I did not check the rendered pages visually (no browser): the route claims are checked through the HTTP status of
each route and the API values behind it. I also did not check the local 375 px overflow claim.
