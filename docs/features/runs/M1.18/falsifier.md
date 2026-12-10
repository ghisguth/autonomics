# M1.18 — falsifier

## Round 1 — 0191812 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I added two throwaway tests (`/tmp/autonomics/Autonomics/probe.py`, subclassing `ParityCase`): a run's
`avgHrBpm` raised 136 -> 150 with only the rule `{section: runs, metric: group}`, and a strength session's `sets`
19 -> 25 with only `{section: strength, metric: exerciseDelta}`. I expected exit 1 with an `unexplained` line; both
exited 0 and printed `explained  deliberate: group rule` / `explained  deliberate: delta rule`.
### Findings
1. `Ledger.find_rule` matches every rule of the section to every dot-less metric. The condition
   `metric.split(".")[0] in (rule["metric"], metric)` is always true when the metric has no dot, because `metric` is
   itself in the tuple. So the committed blanket rules (`runs group`, `runs sessions`, `runs verdict`, `runs z4Min`,
   `strength exerciseDelta`) explain ANY difference in runs or strength: pace, HR, power, load, distance, presence,
   tonnage, sets, dates. This is exactly the "blanket rule hiding a real regression" trap the brief names. The keyed
   fastest/pace rules are also never needed, and they hide every other metric on their dates. Only `delta.*` metrics
   happen to match correctly. Shown by `.venv/bin/python /tmp/autonomics/Autonomics/probe.py` (2 FAIL, see the
   experiment). Smallest fix: `rule["metric"] in (metric, metric.split(".")[0])`. Add a test where a rule for another
   metric of the same section leaves the difference `unexplained` (and the rule `unused`). With that one-line fix
   applied to a copy, the live run still gives exit 0 with the same counts
   (`compared 1043  match 953  rounding 10  explained 80  unexplained 0`), so the YAML rules hold. Only the matcher
   is wrong.
2. The same bug means the live stdout names the wrong cause. Today every keyed `fastest1kS`/`fastest5kS` line and
   both `avgPaceSPerKm` lines print `deliberate: run type from the ordered rule list...` (the first covering rule is
   the `group` blanket), not their own rule. The pace lines print kind `deliberate` where the YAML says `rounding`.
   That breaks the contract line `<outcome>[  <kind>: <why>]`, and a report that groups the non-match lines by kind
   (Done-when 1) would group them wrongly. The fix for finding 1 fixes this too: I checked it on the patched copy.
### Done-when
- Live run exits 0 with the counts line — NOT met as a proof. `.venv/bin/python tools/poc_parity.py` gives exit 0 and
  the claimed counts with 10 not-compared lines. But the exit 0 rests on the broken matcher (finding 1), and the
  printed kinds and causes are wrong for 18 lines (finding 2). After the fix, re-run and paste it.
- Non-loopback refused — met: `--base-url https://autonomics.example/autonomics` gives one `error:` line, exit 2. The test
  checks that the server saw no hits.
- Tests — partly met: 17 OK at HEAD, all under `tools/tests/`, and `git status` is clean afterwards. The cases the
  brief lists are present. Missing: no test can catch a rule covering another metric (finding 1). Adding the
  `metric` key test turns that into a real red/green proof.
- `make check` / `make check-task` — check-task not yet run (expected after GO).
### Observations
- Group-delta pace lines print the POC as `-0:07/km` and the API as `-37.1` (`show_api` has no `dpace` branch). The
  brief asks for both values in the POC's unit, so give `dpace` an `m:ss/km` rendering with its sign.
- `pair_by_date` calls `Decimal(row["Dist (km)"])`. A `—` distance would raise `InvalidOperation`, which is not
  mapped to exit 2 (a traceback). This does not happen with today's data.
- `urlopen` follows redirects, so a loopback server could send the tool to another host. The risk is low because the
  only server is our own app.
- I checked the scope against `git diff --stat`: only the briefed files changed. All report table columns are mapped
  (summary rows, run, strength and weekly headers checked against the real report's headings only, no values copied).
### Not reviewed
- I did not check each keyed fastest-split cause against the archive meta and FIT records. One rule (2026-10-31 5 km)
  is a value-against-value difference of over a minute, not a dash, and rests on the ANALYTICS.md §3 precedence.
- I did not redo the implementer's 28-hunk mutation sweep.

## Round 2 — 5afccfe (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran both round-1 probes (`/tmp/autonomics/Autonomics/probe.py`) against HEAD. A `runs group`
rule with a changed `avgHrBpm`, and a `strength exerciseDelta` rule with changed `sets`, now give
`unexplained 1` plus an `unused explanation` line, as expected. In the falsify worktree I then undid each fix in
3eb561e one at a time and ran the suite:
- the old `find_rule` condition: `test_a_rule_for_another_metric_does_not_explain` FAIL;
- the `dpace` branch removed: `test_a_delta_rule_covers_the_delta_fields_and_shows_the_report_unit` FAIL;
- the old `Decimal(row["Dist (km)"])`: `test_a_dash_distance_is_not_a_crash` ERROR.

Every new test goes red without its fix.
### Findings
none
### Done-when
- Live run exits 0 — met: `.venv/bin/python tools/poc_parity.py` exits 0 with
  `compared 1043  match 953  rounding 10  explained 80  unexplained 0`. Each fastest-split line now gives its own
  cause (`deliberate: the FIT records win...`). Both `avgPaceSPerKm` lines show `rounding:`. Group-delta paces print
  in the report unit (`-0:37/km`).
- Non-loopback refused — met (round 1, code unchanged): one `error:` line, exit 2, no request.
- Tests — met: 20 OK at HEAD, all under `tools/tests/`; `git status` is clean apart from this inert run file.
- `make check` / `make check-task` — check-task not yet run (expected after this GO and the stamp).
### Missed earlier
none
### Observations
- The 2026-10-31 fastest5kS cause is accepted on the implementer's archive reading: the meta split equals the POC
  value and the API value comes from the FIT records (ANALYTICS.md §3 precedence). I did not re-derive it.
- `urlopen` still follows redirects (round 1 note; low risk, own app only).
### Not reviewed
none beyond round 1's note on the per-date fastest-split causes
