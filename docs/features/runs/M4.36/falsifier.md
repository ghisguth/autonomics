# M4.36 — falsifier

## Round 1 — 9efec11 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I set `OTHER_REASON` back to "per-activity detail has no read route" in `tools/poc_parity.py` in
my worktree and ran `test_poc_parity`; I expected the new test and the golden test to fail; both failed
(42 run, failures=2), so the new test does guard the reason text. I then read the POC's per-run formatter to test
the claim that the real detail format is unknown, and found it is known and overlaps `GET /api/activities`.
### Findings
1. The fix does not do "where the new route covers a POC item, compare instead of skipping". The POC per-run detail
   (`export_progress.py:844` `_fmt_run` in the POC checkout, not unknown) is a `### <date> — <name> @ <place>`
   heading and an Overview table: Distance, Duration, Avg Pace, Avg HR, Max HR, Avg Power, Elevation Gain, Avg
   Respiration, Training Load, Aerobic TE, Fastest 1km/5km, then zones. `ActivityDto` returns `DurationS`,
   `ElevationGainM`, `AerobicTe`, `Z1Min`..`Z5Min`, which `RUN_FIELDS` (the Run Workout Comparison) never compares,
   and the tool never calls `/api/activities` (`grep -n '/api/' tools/poc_parity.py`). The date is in the heading,
   so a match by date (as the runs comparison does) needs no name. Smallest fix: compare the Overview rows of each
   run detail against `GET /api/activities` by date and kind, mark only name, place and the fields the DTO lacks
   (Norm Power, Cadence, Calories, VO2 Max (session), Body Battery Δ, Training Effect, Running Dynamics) as not
   compared. The orchestrator widens Touch to the parity fixtures (`tools/tests/fixtures/poc-report.md` and the
   fake API data) or re-briefs; the fixture's bare heading is a fixture gap, not a reason to skip.
2. The new reason is not true: "the run rows are compared under Run Workout Comparison" covers 11 columns, not
   Duration, Elevation Gain, Aerobic TE or zones Z1-Z3/Z5 that the skipped section holds —
   `sed -n 113,118p tools/poc_parity.py`. Fixed by finding 1; if a part stays uncompared, the reason names it.
### Done-when
- `git grep -n 'no read route' -- tools` prints nothing — met (exit 1, no output, in the lane).
- A new Python test fails at BASE and passes after — met for the reason text (my mutation turns it red), but
  the test only pins wording; there is no comparison to test (finding 1).
- `make check` GREEN — not re-run (claimed GREEN).
- Fix: "where the new route covers a POC item, compare instead of skipping" — NOT met (finding 1).
### Observations
The golden line 16 is now 148 characters; fine for a golden file, but a shorter reason reads better in the output.
### Not reviewed
`make check` itself; the fake API fixture shape a per-activity comparison would need.

## Round 2 — d1c4597 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I cut the zone loop in `compare_activity` to `ACTIVITY_ZONES[:3]` (Z4, Z5 never compared); I
expected the zone test and the golden to fail; both failed (45 run, failures=2). I then dropped the run filter in
`compare_activities` (`if activity["kind"]:` so strength sessions pair with run blocks); I expected red; 13 tests
failed, the golden among them. Each file restored, worktree clean.
### Findings
none. Round 1 finding 1: `compare_activities` now fetches `GET /api/activities` and compares every Overview row the
DTO carries (Distance, Duration, Avg Pace, Avg HR, Max HR, Avg Power, Elevation Gain, Avg Respiration, Training
Load, Aerobic TE, Fastest 1km/5km, Z1-Z5) by date, paired by order, presence for the unpaired. Finding 2: the eight
`not compared: Running Activities / …` lines name only what the DTO lacks (checked against `ActivityDto`) and the
name or place. A missing Running Activities section adds no new usage error: the POC omits it only when there are
no runs, and then Run Workout Comparison, already required, is absent too.
### Done-when
- `git grep -n 'no read route' -- tools` prints nothing — met (exit 1, no output, in the lane).
- A new Python test fails at BASE and passes after — met: four new tests in `test_poc_parity.py`, my two mutations
  turn them red; golden diff (252 to 286 compared, 8 reason lines) is in the lane.
- `make check` GREEN — not re-run (claimed GREEN).
- Fix "compare where the new route covers a POC item" — met (above); scope matches the amended Touch list
  (`git diff 8bc5760 --stat`: the 4 listed files).
### Observations
`OTHER_REASON` "no comparison for this section yet" now prints for no section in the fixture; fine as a fallback.
### Not reviewed
`make check` itself; a real POC report with two runs on one date (pairing order relies on both sides sorting by
start time).
