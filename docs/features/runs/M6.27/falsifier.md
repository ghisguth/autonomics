# M6.27 — falsifier

## Round 1 — 989d3588 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated each fix line and ran the named test; all seven probes went red; HEAD stayed green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted the RetryDays.Add line; ran both named tests | Done-when (a); fix: SyncRunner.cs | caught: both red |
| E2 | Dropped the leftOut bound; ran InsideTheWeek test | Done-when (b); fix: SyncService.cs | caught: red |
| E3 | Neutralized `!retried`; ran the RetriedDay test | Done-when (c); fix: SyncService.cs | caught: red (line 708) |
| E4 | Made the endpoint filter always true; ran the Theory | Done-when (d) | caught: failed 1, succeeded 2 |
| E5 | Made `transient` always true; ran the Theory | Done-when (e) | caught: failed 1, succeeded 2 |
| E6 | Checked out Base with only the HEAD test file | Done-when (f) | caught: red at Base (660); marker test green |
| E7 | Dropped the `!CoveredDays` clause; ran the Unparseable test | bug class: SyncService.cs:158 | caught: red |
### Findings
none
### Outside the change
none
### Done-when
- RetryDays property + CoveredDays summary — met: verbatim in `src/Autonomics/Sync/SyncRunState.cs:34-38`.
- SyncRunner using + failure branch — met: verbatim; E1/E4/E5 show it is exactly the fix's behaviour.
- SyncService threading + ResumeFrom — met: verbatim; E2/E3/E7 red on the bounds and clauses.
- Doc comments, migration untouched — met: one line each; no migration file in the diff.
- GARMIN.md + DATA-MODEL.md — met: the brief's text; wrap check green inside `make check`.
- Tests — met: verbatim; red at Base (E6), green at HEAD; passes-at-base marker honest (E6).
- Test commands — met: re-run at 989d3588: 56/56 SyncComponentTests, 14/14 SyncWindowTests.
- Falsifier experiments (a)-(f) — met: all six reproduced and caught (E1-E6); E7 the bug class.
- SPA none — met: no SPA file in the diff; visual-baselines ok in `make check`.
- `make check` — met: re-run, GREEN. `make check-task` pending by design (step 7, after this GO).
### Observations
- The brief's experiments (a)/(b) cannot run literally here: deleting the whole `if` trips IDE0005 (the
  `using Autonomics.Analytics.Projections;` becomes unused) and dropping `day <= leftOut` trips IDE0059
  (unused `leftOut`), both errors; semantically identical stand-ins were used and gave the claimed reds.
- Bug class "a day lost forever", other paths traced and green: Unparseable and no-answer days hold via the
  first clause (E7 proves it is load-bearing); NoData covers (no hold, per brief); an outage stop or
  cancellation ends the run Failed, which records no resume_from and replans from the last success; runs are
  gated one at a time, so no concurrent-window path; the `day >= resumedFrom` half of `retried` is the
  brief's acknowledged known-unpinned.
### Not reviewed
`make check-task` (the implementer's step 7); no visual baselines changed, none to compare.
