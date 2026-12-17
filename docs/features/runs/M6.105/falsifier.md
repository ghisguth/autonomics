# M6.105 — falsifier

## Round 1 — dfa5d9c9 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I deleted the probe's `StopFor` call and each added fix line; each time the matching test went red.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E0 | full class unmutated | gate: NoBodyOrSecret | equivalent: its probe answers the sample, no new Warning; 91/91 |
| E1 | delete the probe's `StopFor` call | Done-when 2 | caught: both probe-stop tests red; daily-call sibling green |
| E2 | delete the `daily.sleep.failed` increment | Done-when 1 | caught: `FailedProbeShouldKeep…` red at the count (0) |
| E3 | delete the `ProbeFailed` log call | Done-when 1 | caught: `FailedProbeShouldKeep…` + `ProbeRateLimitedStop…` red |
| E4 | flip `recorded` at the probe call | fix: SyncRunner.cs:155 + SyncRunner.cs:166 | caught: both stop tests red, `[]` |
| E5 | drop the refresh branch's `!recorded` add | fix: SyncRunner.cs:155 | caught: `ProbeRefreshStop…` red, refresh only |
| E6 | drop the `_session.Stopped is not null` leg | fix: SyncRunner.cs:164 | caught: `ProbeRateLimitedStop…` red, no stop |
| E7 | `KindOf` argument forced to null | fix: SyncRunner.cs:152 | caught: `ProbeRefreshStop…` red (stops at probe failure) |
| E8 | `Status ?? 0` → `?? -1` | fix: SyncRunner.cs:397 | caught: `FailedProbeShouldKeep…` red, line reads `HTTP -1` |
| E9 | outage compare forced always true | Done-when 3 | caught: `FailedProbeShouldKeep…` red, run `Failed` at probe |
| E10 | probe resets on non-outage | bug class: SyncRunner.cs:398 (paths E1,E6,E7,E9,E11) | caught: `RejectedProbe…` red |
| E11 | add `refresh` before `own` in that branch | Done-when 2 | caught: `ProbeRefreshStop…` red, wrong order |
### Findings
none
### Outside the change
none
### Done-when
- Failed probe logs one Warning, raises `daily.sleep.failed` — met: E2, E3, E8 red; class run 91/91 green
- Shared stop helper records the probe failure, refresh after — met: E1, E4, E5, E6, E7, E11 red; sibling green
- Non-stop probe failure stays `Succeeded`, `failed_steps` `[]` — met: E9 red; assertions green
- Non-outage probe failure never resets the outage count — met: E10 red; `RejectedProbe…` green
- Three tests red first — met: E1–E3 re-run each fix line's absence, red; those lines are absent at BASE
- GARMIN.md bullet + probe comments in the code commit; report — pending: report; doc and comments in (2b08aa4)
- Class tests + `make check` + `make check-task` — pending: check-task; class re-run 91/91 exit 0; check per implementer
- Falsifier experiment (delete the stop block, tests red) — met: E1
- `make visual`: none — met: grep of visual specs exits 1; no PNG in the diff
- No production deploy — met: nothing deploys; lane mode
### Observations
none
### Not reviewed
`make check` not re-run (implementer green); the report is written after this round.
