# M1.23 — falsifier

## Round 1 — 4940708 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated `tools/poc_parity.py` one line at a time in a worktree and ran
`tools/tests/test_poc_parity.py` (33 tests, green before each mutation). The changes: recovery rounding set to
ROUND_DOWN, the `fitnessAge` truthiness filter removed, the presence line for an API-only date removed, `api[date]`
used instead of the all-null fallback, and the no-body-readings preflight disabled. I expected each to turn a test red,
and each did (3, 1, 3, 28 and 1 failures). Three mutations stayed green: dropping the `seq` tie-break in
`last_by_date`, reversing it (`-seq`), and relabelling fitness trend 2. See Observations. I also re-ran `make parity`
against local Rancher. It exited 0 with `compared 5130  match 4991  rounding 15  explained 124  unexplained 0`, the same
as the claim.

### Findings
none blocking.

### Done-when
- `make parity` exits 0 against local Rancher: met. I re-ran it and got the counts line above. The 124 explained lines
  are 80 old ones plus 44 `energy hydrationMl` `poc-bug` lines. In the API, `hydrationMl` holds only `0.0` or null for
  the period, and the report's Hydration column has no non-dash cell, so the rule covers exactly the falsy-zero case.
  The 15 rounding lines include 5 `scale weightKg`. All 5 API weights end in 5 at the second decimal, so they are
  genuine `.1f` ties. The pasted counts line and the explained-by-cause list are for the implementer's report.
- New tests against the invented fixture and server routes: met. Recovery 20.6 is a match and 21.0 a difference. ACWR
  1.24 is a match and 1.26 a difference. The later scale reading is compared, and swapping the readings gives a
  difference. `bpDiastolic 80 vs 82` is caught. `—%` vs null matches, and against 95 it is a difference. Fitness
  trend 1 is a difference, and null vs `Unknown` is covered by the golden's dash rows. Sweat 0 vs `—` is unexplained.
  The scale and tape presence cases and exit 2 are covered. The golden was updated.
- Registry note test (a run present on the API side only): met. It is marked passes-at-base. It went into commit 1,
  which the claim discloses.
- POC-PORTING.md §5: met. The **Compared** bullet covers the daily sections, the last-reading rule, the kinds
  `recovery` and `acwr`, the column-level `not compared` line and the new exit 2.
- `make check` / `make check-task`: per the claim and not re-run here; check-task belongs to the implementer.
- Scope: met. The diff touches only `tools/poc_parity.py`, `tools/poc_parity.yaml`, the test, the fixture, the golden
  and POC-PORTING.md. The arg.py files belong to other tasks.
- Field coverage on live data: met. Every API field named in `DAILY_COLUMNS` exists in the live `/api/wellness` or
  `/api/body` JSON. Blood pressure is a dash on both sides for all 97 days, so live data does not exercise it; the
  bpDiastolic unit test does.

### Observations
- The brief and POC-PORTING.md both state the tie-break "greatest `measuredLocal`, then `seq`", but no test pins it.
  Reversing it to `-seq` keeps the suite green. It is harmless today: the API already orders readings by seq, the sort
  is stable, and live data has no two same-kind readings with the same `measuredLocal`. A test with two scale readings
  at the same `measuredLocal` and seq 1 and 2 would pin it.
- `TREND` label 2 (`Maintaining`) is not in the fixture. Only the live run covers it, where all 97 rows match.
- The §5 **Outcomes** bullet's list of exit-2 causes does not name "no body readings". The **Compared** bullet does.

### Not reviewed
I did not run a BASE worktree to confirm "12 new tests fail at BASE". `make check-task` checks that.
