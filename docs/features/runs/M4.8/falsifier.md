# M4.8 — falsifier

## Round 1 — 1bc5d520 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In `worktrees/falsify-M4.8` I mutated every branch the diff adds and ran `SyncMetricsTests` in
isolation after each (3 tests, ~10s per round). I expected each behaviour change to turn a test red. The four record
sites and the asserted tags bite: deleting the finish-point record, either skip record, or misspelling `failed` goes
red as the claim says (E1-E3, E6), and the brief's own falsifier experiment reproduces (E1). Six lines escaped: the
gauge seed, the `Succeeded` stamp guard, the gauge's no-data guard, and the `partial`, `schedule` and `catchUp`
wire-name arms — deleted or misspelled, all still 3/3 green (E4, E5, E7, E8). The code itself is right against the
brief: every wire name matches its enum's JSON member, every panel and alert expr matches the wire name, the pins
moved (E10) and a planted OTel name reddens the dashboard pin (E11). At Base the final test file is 3/3 red (E9).
So class `tests`: the behaviour is right, the proof for those six lines is missing.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted `RecordFinished` at finish; ran class | `fix: SyncService.cs:484` | caught: ManualRun + CoolDown red (2/3) |
| E2 | Deleted first `RecordSkipped`; ran class | `fix: SyncService.cs:192` | caught: CoolDown red (1/3) |
| E3 | Deleted backfill `RecordSkipped`; ran class | `fix: SyncService.cs:387` | caught: BackfillChunk red (1/3) |
| E4 | Deleted the gauge-seed block; ran class | `fix: SyncService.cs:268-272` | escaped: 3/3 green |
| E5 | Stamp guard -> `!= Running`, stamps every finish | `fix: SyncMetrics.cs:49` | escaped: 3/3 green |
| E6 | `failed` -> `Failed` (control); ran class | `fix: SyncMetrics.cs:78` | caught: CoolDown red (1/3) |
| E7 | Dropped `seconds > 0` guard (always observe) | `fix: SyncMetrics.cs:64` | escaped: 3/3 green |
| E8 | Misspelled partial/schedule/catchUp | fix: SyncMetrics.cs:77, fix: SyncMetrics.cs:86-88 | escaped: 3/3 green |
| E9 | Final test file at Base 57219e8e, rebuilt, ran | Done-when 5 | caught: 3/3 red "runs" at Base, green at HEAD |
| E10 | Ran Grafana pins; subject, suppressions, backlog | Done-when 2, gate: alert pins | caught: 13 OK; absent at Base |
| E11 | Planted `autonomics_sync_runs` (no `_total`) | `gate: dashboard Sync pin` | caught: pin red (1 of 13) |
| E12 | FinishRunAsync always sets FinishedAt | `fix: SyncMetrics.cs:44-47` | equivalent: null unreachable here |
| E13 | No call records Running/Stub rows | fix: SyncMetrics.cs:75, fix: SyncMetrics.cs:80 | equivalent: unreachable |
| E14 | Switch defaults unreachable | fix: SyncMetrics.cs:81, fix: SyncMetrics.cs:90 | equivalent: exhaustive |
| E15 | Status arms asserted: E1/E6 reds | fix: SyncMetrics.cs:76, fix: SyncMetrics.cs:79 | caught: pins bite |
| E16 | Trigger arms asserted: E3 red | fix: SyncMetrics.cs:87, fix: SyncMetrics.cs:89 | caught: pins bite |

### Findings
1. The gauge seed escapes (E4): deleting `SyncService.cs:268-272` leaves 3/3 green. The brief mandates it — a
   restarted process recovers the true value at its first run, the whole `noDataState: OK` rationale — and without
   it, a process restarted while syncs fail exports no gauge, so the stale alert stays silent through exactly the
   outage it exists for. It is testable without a seam, against the claim that it is not: every harness stamps only
   2026-12-09-epoch values, so a value no run produces is distinguishable. Give the store a last success the
   process never stamped — a raw `INSERT INTO sync_runs` via `harness.ExecuteAsync` (the harness seeds
   `garmin_daily_raw` this way), or the store's `StartRunAsync`/`FinishRunAsync` at a unique fake-clock instant —
   then a failing run (hrv blocked, so nothing re-stamps), then assert the gauge carries that instant. Shown by: in
   falsify-M4.8 delete the block, then
   `dotnet src/Autonomics.ComponentTests/bin/Debug/net11.0/Autonomics.ComponentTests.dll`
   `--filter-class Autonomics.ComponentTests.SyncMetricsTests` -> 3/3 green. Smallest fix: that probe test in
   `SyncMetricsTests`.
2. The `Succeeded` stamp guard escapes (E5): changing `SyncMetrics.cs:49` to `!= SyncRunStatus.Running` (stamp on
   every finished run) leaves 3/3 green, and the wrong direction masks the stale alert — a day of failed runs would
   keep the gauge fresh. Testable without a seam: in the CoolDown test, which already fails a run, set the clock to
   a unique instant before the first run and assert no gauge point equals that run's `StartedAt`; deterministic,
   since no other harness runs at that instant. Shown by: the E5 edit, same run -> 3/3 green. Smallest fix: that
   assertion in `SyncMetricsTests`.
3. The gauge's no-data guard escapes (E7): always observing (E7) exports `0` on a fresh process, so
   `time() - 0 > 26h` fires the stale alert on every deploy — the brief's Known-traps scenario — and 3/3 stay
   green. No seam-free test can reach the empty-vs-zero case: it needs a fresh process, the static is shared with
   the parallel suite, and `make check` refuses a test-only seam. Shown by: the E7 edit, same run -> 3/3 green.
   Smallest fix: an Amendment recording the guard as review-proven, or a shape the implementer proposes; I could
   not find one.
4. The `partial` wire name escapes (E8): no test exports a run that ends `Partial`, though recipes exist
   (`SyncBackfillComponentTests`, `SyncComponentTests` assert `SyncRunStatus.Partial`). Shown by: the E8 edit,
   same run -> 3/3 green. Smallest fix: port a partial-ending recipe into `SyncMetricsTests` with the collector
   and assert `sync_status="partial"`.
5. The `schedule` wire name escapes (E8): the Backfill test already exports a schedule/failed point (its
   during-pause run reaches `RecordFinished`) but asserts only skipped/backfill. Shown by: the E8 edit, same run ->
   3/3 green. Smallest fix: assert the `schedule`/`failed` point in that existing test; no new recipe needed.
6. The `catchUp` wire name escapes (E8): no test triggers `SyncTrigger.CatchUp` through the collector; catch-up
   recipes exist (`GarminAuthComponentTests`, `SyncRunsComponentTests`). Shown by: the E8 edit, same run -> 3/3
   green. Smallest fix: a CatchUp-triggered run in `SyncMetricsTests` asserting `sync_trigger="catchUp"`.

### Outside the change
none

### Done-when
- SyncMetricsTests green, runs with `make test` — met: baseline in falsify-M4.8
  `total: 3 / failed: 0 / succeeded: 3`; the file sits in ComponentTests, which `make test` discovers.
- `-k Grafana` green with the new pins — met: re-ran at HEAD, `Ran 13 tests ... OK`; the Sync panel and the alert
  file did not exist at Base (E10), so the pins were red there.
- Alert-rule pins — met: read `deploy/grafana/alerting/autonomics.yaml` and both kustomizations against every
  clause (apiVersion 1; one group `autonomics-sync`, folder `Autonomics`, `interval: 1m`; both uids
  `autonomics-`-prefixed; `for:` and `noDataState: OK` per rule; `job="autonomics/autonomics"` in both exprs; no
  `contactPoints`; generators: namespace observability, `disableNameSuffixHash`, no annotations); the four
  `GrafanaAlertRuleTests` green.
- ARCHITECTURE.md — met: `grep -c "backlog task M4.8" docs/architecture/ARCHITECTURE.md` -> 0; the Observability
  section names the three instruments, the Sync row and the two alerts (commit b5e82f32).
- A test red at Base, named with its project — met: E9 — 3/3 red at 57219e8e with the final file
  (src/Autonomics.ComponentTests/SyncMetricsTests.cs), 3/3 green at HEAD.
- Falsifier experiment (delete the counter record) — met: E1, the succeeded-run assertion red.
- `make check` then `make check-task` green — pending: `make check` is red on `history` — tip 1bc5d520's subject
  `test:` is outside `AREAS` (check.py:77-78 allows `tests`, not `test`); the lane cannot amend, Main owns the
  reword (M1.43 round 1 precedent), and the reword needs a round-2 re-check at the new sha before any stamp.
  `make check-task` runs after the verdict, never by the falsifier.
- No SPA/DTO change — met: the diff touches no ClientApp or response-DTO file; no visual shot changed.

### Observations
- `deploy/grafana/alerting/autonomics.yaml` has no trailing newline (git: "\ No newline at end of file"); harmless
  to YAML parsers, worth fixing in the reword commit.
- The rules' threshold nested model (`evaluator.params: []`, `query.params: [B]`) follows the brief's "pin
  structure, not bytes"; the exact v10.2 model is normally UI-exported, so the first live mount in LetUsCook is
  the real check — that step is already recorded as user-run in the YAML header and ARCHITECTURE.md.
- `RecordFinished` builds the `TagList` twice per run (counter and histogram); a few runs a day, so not worth
  changing — noted only.
- MTP quirk confirmed: `--filter-class` needs the fully-qualified class name; `--filter-method` matches nothing.

### Not reviewed
- The full ComponentTests suite (760 tests) and `make check`'s non-history areas: the implementer's runs cover
  them; I ran only `SyncMetricsTests` in isolation — which is also what the escapes need, since no other test
  reads the gauge (contamination can only mask, never catch).
- No live Grafana or cluster (repo-side only, per the brief).

## Round 2 — f6e065f5 (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I re-ran every round-1 escape against the fix commit in `worktrees/falsify-M4.8` (at f6e065f5, built
warm). Five of the six now bite: deleting the gauge-seed block reddens the new seed test (E18), loosening the stamp
guard to `!= Running` reddens the CoolDown test's new ShouldNotContain (E19), and misspelling
partial/schedule/catchUp together reddens exactly the three tests that assert them (E21). The no-data guard at
SyncMetrics.cs:64 still escapes (E20, 6/6 green): no seam-free in-process test can reach the empty-vs-zero case (the
static is shared with the parallel suite; `make check` refuses a seam — rounds 1 and 2 agree), and the gate refuses a
GO round carrying an escaped in-scope row, so this round is NO-GO on that one line. The Amendment round 1's finding 3
named is the path, and the implementer is taking it to Main. I also probed the seed test's one new exposure — the
process-wide static that parallel classes stamp — with a throwaway class running 400 back-to-back verified-succeeded
runs alongside `SyncMetricsTests`: 7/7 green, the seed assertion held (E22). The fix commit adds no production branches
(tests plus the yaml trailing newline), so round 1's branch rows stand.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E17 | Baseline: ran `SyncMetricsTests` at f6e065f5, no mutation | Done-when 1 | caught: 6/6 green, 6.1 s, in the worktree |
| E18 | Deleted the gauge-seed block at SyncService.cs:268-270; ran class | fix: SyncService.cs:268-270 | caught: `ARunAfterARestartShouldSeedTheGaugeFromTheStoredLastSuccessAsync` red (1/6), the gauge carries no point |
| E19 | Stamp guard `== Succeeded` -> `!= Running` at SyncMetrics.cs:49; ran class | fix: SyncMetrics.cs:49 | caught: `CoolDownSkippedRunShouldExportTheSkippedStatusAsync` red (1/6), via the new no-failed-instant assertion |
| E20 | Dropped the `seconds > 0` guard at SyncMetrics.cs:64 (always observe); ran class | fix: SyncMetrics.cs:64 | escaped: 6/6 green — the guard stays review-proven; the Amendment is the path (finding 1) |
| E21 | Misspelled partial (SyncMetrics.cs:77), schedule (SyncMetrics.cs:86) and catchUp (SyncMetrics.cs:88) at once; ran class | fix: SyncMetrics.cs:77, fix: SyncMetrics.cs:86, fix: SyncMetrics.cs:88 | caught: exactly the Partial, Backfill and CatchUp tests red (3/6), no others |
| E22 | Throwaway class: 400 verified-succeeded runs back to back (per-run `Succeeded` assert, solo run green) alongside `SyncMetricsTests`; the run log shows 6 completed while the hammer was still active | Done-when 1 | caught: 7/7 green — the seed assertion survives concurrent stamping under the strongest hammer I could build |
| E23 | `tools/check.py quick --base 57219e8e` at f6e065f5 | Done-when 7 | caught: only `history` FAIL (1bc5d520's `test:` subject); the run's other two FAILs were my own probe artifacts (hammer.log, the hammer class), removed before this round |

### Findings
1. The no-data guard at `src/Autonomics/Sync/SyncMetrics.cs:64` is still untested (E20): always observing exports `0`
   on a fresh process, so `time() - 0 > 26h` fires the stale alert on every deploy — the brief's Known-traps scenario —
   and the class stays 6/6 green under the mutation. No seam-free in-process test reaches the empty-vs-zero case
   (rounds 1 and 2 agree), and the gate refuses a GO carrying an escaped in-scope row and a stamp with no caught or
   equivalent row naming the line, so the task cannot be stamped until this closes. Shown by: in falsify-M4.8 delete
   the guard, then
   `dotnet src/Autonomics.ComponentTests/bin/Debug/net11.0/Autonomics.ComponentTests.dll`
   `--filter-class Autonomics.ComponentTests.SyncMetricsTests` -> 6/6 green. Smallest fix: the Amendment round 1's
   finding 3 named (the guard review-proven), which the implementer is taking to Main; the only other closure I can
   see is restating the zero-safety in the alert expr (an `and max(...) > 0` clause), which makes removing the code
   guard behaviorally equivalent and lets a future round carry an `equivalent:` row — Main's call, not mine to design.

### Outside the change
none

### Done-when
- SyncMetricsTests green, runs with `make test` — met: E17 6/6 in the worktree; the file sits in ComponentTests, which
  `make test` discovers.
- `-k Grafana` green with the new pins — met: round 1 (13 OK); the only later change to a pinned file is the yaml's
  trailing newline (E-rows E17-E21's baseline and the implementer's green `make check` cover it; the pins parse YAML).
- Alert-rule pins — met: round 1, read clause by clause; f6e065f5 changes no rule content (diff is the newline only).
- ARCHITECTURE.md — met: round 1 (`grep -c "backlog task M4.8"` -> 0); untouched since.
- A test red at Base, named with its project — met: round 1 E9 (3/3 red at 57219e8e with the then-final file) plus the
  implementer's direct observation of 6/6 red at 57219e8e with the final file; the three new tests join the red set
  because the collector is empty at Base (no instrument exists) [inference from E9 and the diff, consistent with the
  observation].
- Falsifier experiment (delete the counter record) — met: round 1 E1; `RecordFinished` is untouched since (E17 green).
- `make check` then `make check-task` green — pending: E23 confirms the one blocker, `history` on 1bc5d520's subject
  (Main owns the reword); the reword needs a round-3 re-check at the new sha before any stamp. `make check-task` runs
  after the verdict, never by the falsifier.
- No SPA/DTO change — met: `git diff --stat 1bc5d520..f6e065f5` is the test file and the yaml only; no visual shot
  changed, no baselines table this round.

### Observations
- Round 1's trailing-newline observation is resolved in f6e065f5 (the "\ No newline" marker is gone from the diff).

### Not reviewed
- The full ComponentTests suite (760 tests): the implementer's `make check` runs cover it; I ran the class in isolation
  and the class plus hammer.
- The seed test's exact flake frequency in the real suite: the hammer's first stamp lands ~3 s into its run and the seed
  test may have run before it; the residual risk is real (shared static, open seed-to-flush window) but unquantified,
  and no red was observed anywhere.
- The Amendment itself — Main's decision, not yet written; E20 stands recorded until it lands.
- No live Grafana or cluster (repo-side only, per the brief).

## Round 3 — c32fe51a (re-check of round 2)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** In falsify-M4.8 at c32fe51a (tree identity first: `git -C <tree> diff lane-old/M4.8-1 HEAD` is the
registry relane note plus the Amendment's yaml and pin only — every C# and test file byte-identical to what rounds
1-2 reviewed, so their results transfer), I re-ran the E7 mutation against the amended expr: dropping the
`seconds > 0` guard at SyncMetrics.cs:64 still leaves 6/6 green in-process (E25), and that is now the right result
— under `... > 26 * 3600 and max(...) > 0` the stale alert is silent whether the guard stands (no series →
`noDataState: OK`) or goes (gauge 0 → `max(...) > 0` false), a genuinely stale process exports gauge > 0 so both
conjuncts hold and it still fires, and the only delta is the stat's "never"-vs-0 display, which the brief's
Amendment names. A control stripping the clause from the expr reddens the extended stale pin (E26), round 1's seed
and partial fixes still bite on the cherry-picked tree (E27, E28), and `check.py quick --base 86a2bfeb` is GREEN
with history ok (E29), closing the item rounds 1-2 left pending. The Amendment diff says exactly what Main's
message says: the settled expr, the pin extended with the `and max(...) > 0` clause, and the comment naming the
Amendment; ARCHITECTURE.md does not quote the expr and is unchanged.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E24 | Baseline: ran `SyncMetricsTests` at c32fe51a, no mutation | Done-when 1 | caught: 6/6 green, 5.8 s, in falsify-M4.8 |
| E25 | Dropped the `seconds > 0` guard at SyncMetrics.cs:64 (always observe), rebuilt, ran class; read the amended expr | fix: SyncMetrics.cs:64 | equivalent: 6/6 green as rounds 1-2 — the right result under the Amendment: the alert is silent either way (no series → noDataState: OK; 0 → `and max(...) > 0` false), a truly stale process still fires (gauge > 0 keeps both conjuncts true), and only the stat's empty-vs-0 display differs, which the brief names |
| E26 | Stripped `and max(...) > 0` from the expr in the yaml (control), ran `-k Grafana`, restored | gate: alert expr pin | caught: the extended stale pin red (1 of 13) — the pin now guards the zero-safety clause; clean baseline 13/13 OK first |
| E27 | Deleted the gauge-seed block at SyncService.cs:268-272, ran class | fix: SyncService.cs:268-272 | caught: ARunAfterARestartShouldSeedTheGaugeFromTheStoredLastSuccessAsync red (1/6) — round 1's E4 fix still bites after the relane |
| E28 | Misspelled `partial` at SyncMetrics.cs:77, ran class | fix: SyncMetrics.cs:77 | caught: PartialRunShouldExportThePartialStatusAsync red (1/6), no others — round 2's E21 carry-over |
| E29 | `.venv/bin/python tools/check.py quick --base 86a2bfeb` at c32fe51a | Done-when 7 | caught: check: GREEN, exit 0, history ok — 523d0f03's `tests:` subject clears the blocker rounds 1-2 recorded |

### Findings
none

### Outside the change
none

### Done-when
- SyncMetricsTests green, runs with `make test` — met: E24, 6/6 at c32fe51a in falsify-M4.8; the file is
  byte-identical to round 2's verified eef6c007 (tree identity).
- `-k Grafana` green with the new pins — met: E26's clean baseline 13/13 OK at c32fe51a; E26's control shows the
  stale pin bites the zero-safety clause.
- Alert-rule pins — met: round 1 clause by clause; c32fe51a touches only the stale expr (appended clause,
  `job="autonomics/autonomics"` kept in both conjuncts) and the comment — apiVersion, uids, folder, `for:`,
  `noDataState:`, no `contactPoints` untouched; the four GrafanaAlertRuleTests green in E26.
- ARCHITECTURE.md — met: round 1 (`grep -c "backlog task M4.8"` → 0); byte-identical since (tree identity), and
  `grep -rn "26 \* 3600\|last_success_timestamp" docs/architecture/ARCHITECTURE.md` → 0 — the Amendment's "does
  not quote the expr" holds.
- A test red at Base, named with its project — met: round 1 E9 (3/3 red at 57219e8e with the then-final file) and
  round 2's observation of 6/6 red with the final file; the C# is byte-identical on the cherry-picked tree, so
  both transfer.
- Falsifier experiment (delete the counter record) — met: round 1 E1; `RecordFinished` untouched since (tree
  identity; E24 green).
- `make check` green — met: E29, `check: GREEN` exit 0 with history ok at base 86a2bfeb, at c32fe51a.
- `make check-task` green — pending: Main runs it after land.
- No SPA/DTO change — met: `git diff --stat 86a2bfeb..HEAD` is the 9 brief files only; no ClientApp, no response
  DTO, no PNG under visual/baselines, so no Baselines table this round.

### Observations
none

### Not reviewed
- The full ComponentTests suite (763 tests): the implementer's green at eef6c007 covers it and c32fe51a adds no
  C# (tree identity); I ran the class in isolation and the `-k Grafana` set.
- Round 2's E19 (stamp guard loosened to `!= Running`) not re-run: SyncMetrics.cs and the test file are
  byte-identical to what E19 verified; I re-ran the two carry-overs the round-3 ask named (E27, E28).
- Live PromQL evaluation: no Prometheus in the sandbox; the amended expr's semantics (`and` over two
  identical-label `max` aggregations, `>` binding tighter than `and`) are standard and judged by reading,
  consistent with round 2's reading.
- No live Grafana or cluster (repo-side only, per the brief).