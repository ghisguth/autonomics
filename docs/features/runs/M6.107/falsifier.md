# M6.107 — falsifier

## Round 1 — 74c18613 (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I reverted the insert-path claim (E1) expecting the chunk-2 409 test to go red at `already.Run.Id`; it
did. I took the pause off the fake clock (E2), collapsed every timer signal onto index 0 (E4) and neutered the
indexed signal's padding (E3); each went red on its own wait. E7 breaks the other path into the stale-409 defect —
the post-chunk finished claim — and the pause-409 test catches it at its `Status` assertion. The walk's early
return (E5) and the claim position (E6) cannot be caught by any test: equivalent. A grep over `src` confirms
`SyncService` keeps no test-only member: its one remaining `internal`, `BackfillJob`, has a production consumer
at `SyncShutdownService.cs:27`.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Drop the chain's claim | Done-when 4a; `SyncService.cs:272` | caught: chunk-2 409 red at `Run.Id` :159 |
| E2 | Drop `, _time` from the pause delay | Done-when 4b | caught: pause-409 red :103, 60 s `TimeoutException` |
| E3 | Padding `<=`→`<` | `fix: SignallingTimeProvider.cs:49` | caught: Garmin pacing test, index out of range |
| E4 | Stuck `_created`: all signal 0 | `fix: SignallingTimeProvider.cs:39` | caught: pause-409 red :109, 60 s |
| E5 | Drop walk's early return | `fix: SyncBackfillComponentTests.cs:713` | equivalent: green, advance unobserved |
| E6 | Claim position new vs old | Done-when 4c | equivalent: no test hook in the gap, window narrower |
| E7 | Drop post-chunk `MarkChainAsync(finished)` | bug class: 409 names stale run | caught: pause-409 red `Status` :117 |
### Findings
none
### Outside the change
none
### Done-when
- Class 26/26 — met: `dotnet test --filter-class '*SyncBackfillComponentTests*'` → `failed: 0 succeeded: 26`
- Seam grep — met: `git grep` of the five seam names over `src` → no output, exit 1
- Red first — met: test names diffed BASE..HEAD identical; 26 `[Fact]` both revisions; E1/E5 pin the claim move
- Experiments (a)(b)(c) — met: E1 red at `already.Run.Id`; E2 red on 60 s caps; (c) equivalent (E6)
- Garmin class — met: `dotnet test` on `GarminConnectClientTests` → `failed: 0 succeeded: 82`
- SPA none — met: `git diff --stat` lists the four in-scope files, none under `ClientApp/`
- `make check` — met: `make check BASE=20709f8f…` in worktree → `check: GREEN`; check-task pending (post-land)
### Observations
none
### Not reviewed
- The BASE class run behind Done-when 3's "passes at Base": the brief records 26/26 green at Base; cap left it out.