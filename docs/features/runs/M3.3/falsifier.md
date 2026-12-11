# M3.3 — falsifier

## Round 1 — 6842a52d (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In my worktree I deleted `api-body.json`, changed `TrainingRollup` run distance rounding from 2 to 1
decimal, and added a `GET api/body/extra` action to `BodyController`; I expected three distinct failures and got 4/13
red: `api-summary` (line 19, `"runDistanceKm": 65.02` expected) and `api-weekly` (line 30) with the first differing line
and a `cp` line, `api-body` with "Baseline file does not exist" and the `cp` line (the file stayed absent afterwards),
and `EveryReadModelRouteShouldHaveASnapshot` naming `api/body/extra`. Then I renamed the DTO property
`SummaryResponse.SwimSessions` to `SwimmingSessions`: only `api-summary` failed, at line 22, `"swimSessions": 0` against
`"swimmingSessions": 0`. Then I pointed `DailyWellnessProjector.MaxHrBpm` at a raw path that does not exist: only
`api-wellness` failed, at line 65, `"maxHrBpm": 158` against `null`, so a projector change does move the snapshots
(raw -> reprocess -> read model). Every mutation was reverted.

### Findings
none

### Done-when
- `--filter-class Autonomics.ComponentTests.ApiGoldenSnapshotTests` passes — met: I ran it at 6842a52d, 13/13 passed
  (11 snapshots, the route guard, the dataset coverage guard), three times, once with `TZ=Pacific/Kiritimati`. All runs
  were identical and green, so the result does not depend on the clock or the timezone.
- Deleting one baseline fails with "Baseline file does not exist" + `cp`, no auto-create — met (experiment above;
  `ls` showed the file still absent after the run).
- Rounding change or DTO rename fails the matching snapshot with the first differing line — met (experiment above).
- Baselines reviewed by eye — met. Throttle history has green 14 / red 6 / unknown 1. `api-wellness.json` has a
  `vo2Trend` with one `improvement` phase. The zeros I found are real counts or values: `seq`, the swim counts and
  sums, and a strength `deltaKg: 0` from 30 -> 30 kg. A missing value is `null` (no-data throttle signals, a
  single-session `firstThirdKg`/`deltaKg`). There are no coordinates and no e-mail. The names are "Morning run",
  "Lower body" and the scrubbed "Sample activityName". The files use LF and end with a newline.
- `git status --porcelain` clean after tests — met for my 8 runs in the worktree. I did not run a full `make test`
  (the claim reports 483 passing and a clean tree). `ReprocessComponentTests` + `EndpointInventoryComponentTests`
  passed 81/81 after the helper move.
- API.md rule 3 — met: it names the test class, the `Baselines/Api/api-<route>.json` location, the `cp`, reviewing the
  diff and committing with the code, and says there is no update flag or auto-create.
- `make check` / `make check-task` — the implementer runs these after this round. Not my gate.

Deviations, judged:
1. The route guard reads the live `EndpointDataSource` instead of the private M3.2 inventory. This is stronger: a new
   GET under `api/` fails without anyone editing a list, as my probe route showed. Excluding `api/export/markdown` is
   justified because it is not JSON and has its own baseline,
   `ExportComponentTests.cs:60` -> `Baselines/ExportMarkdown.md`.
2. The unknown day comes from the sleep/readiness gap. The baseline shows that 2026-11-26, a day with no rows at all,
   is still judged green from the windowed values. The brief's intent (an `unknown` in the snapshot, guarded) is met.
3. `SeedActivityAsync(main, factory, id)` with `using static RawSeed` is a mechanical move. It has the same body and
   its callers' tests pass.

### Observations
- The `JsonNode` re-indent re-encodes strings with the default encoder (`api-settings.json:110` shows `>=`). If
  the server changed only its escaping of such characters, the snapshots would not see it. Number tokens are kept as
  served (`"slope": 0.10`). The brief prescribes this method, so this is informational.
- `api-wellness-vo2` did not move under the `maxHrBpm` mutation, which is correct for a subset. It only pins the
  metric echo and `vo2Trend`.

### Not reviewed
I did not run full `make test` or `make check-task` (the implementer does). I did not neuter the coverage guard's own
assertions.
