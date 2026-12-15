# M6.26 — falsifier

## Round 1 — e909e954 (first pass)
**CODE:** n/a (T1)
**TASK:** GO
**Experiment:** In the scratch worktree I put back the defect-1 body
(`return new GarminFetchFailed<string>(Unexpected, summary.Step);`): the new test went red 2/2 on the `ShouldBeOfType`
line. I then deleted the `Task.Delay` block: the build itself went red with IDE0052 (never-read field) — the literal
state the brief's red recipe describes; neutering the condition to `> TimeSpan.MaxValue` made the pacing test red on
`beforeDelay should be 3 but was 4`, and moving the delay into `ExecuteAsync` before every request made it red on
`System.TimeoutException` (open times out). I expected green only at HEAD; all three mutations failed in exactly the
way the brief predicts, so the tests can fail.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted defect-1 body | fix: GarminConnectSession.cs:223 | caught: new test red 2/2 at ShouldBeOfType |
| E2 | Deleted delay block; ran test | fix: GarminConnectSession.cs:227 | caught: build error IDE0052 (unread field) |
| E3 | Neutered condition; ran pacing test | fix: GarminConnectSession.cs:227 | caught: red at beforeDelay (3 vs 4) |
| E4 | Moved delay into ExecuteAsync, reran | fix: GarminConnectSession.cs:291 | caught: TimeoutException on open |
| E5 | Read DI line and all construction sites | Done-when 5, 7 | caught: DI passes RequestDelay; others Zero |
| E6 | Retained rows + Zero suite; read cancel | bug class: summary/pacing paths | caught: 80/80; cancel honoured |
### Findings
none
### Outside the change
none
### Done-when
- Defect 1 code: exact two-line body at the non-object branch, `if` condition kept — met: read
  `GarminConnectSession.cs:221-225` at HEAD; body is the brief's two lines (comment + `return fetched;`), tabs;
  nothing else in the method changed for defect 1.
- Defect 1 red test: new method after `StatsAndBodyShouldNotAskForTheDateRangeWhenTheSummaryIsNoObjectAsync`, content
  as in the brief, red at Base on `ShouldBeOfType` for both rows — met: placed at `GarminConnectClientTests.cs:507-526`
  directly after the modified test, content matches; red-at-Base shown by E1 (the old body restored against this exact
  test fails both rows on the `ShouldBeOfType` line), consistent with the implementer's Base run.
- Deleted `[]`/`7` rows and the dead `if (expected == "Unexpected")` block; other four rows and the two request
  assertions stay — met: read `GarminConnectClientTests.cs:485-505`; four `InlineData` rows remain, the two request
  assertions remain, dead block gone.
- Defect 2 code: client fifth param after `time` with the exact doc line, stored and passed to the session; session
  same last param + `_requestDelay`; block immediately before the `dateRange` call, after the non-object early return;
  no other request waits — met: `GarminConnectClient.cs:30-32,43,51`, `GarminConnectSession.cs:35,41,48,227-230`;
  grep shows the session's only `Task.Delay` is the new block.
- DI passes `Sync:RequestDelay` with `using Autonomics.Sync;`, no new setting — met:
  `GarminAuthServiceCollectionExtensions.cs:46` passes `IOptions<SyncOptions>.Value.RequestDelay`, the same value
  `SyncService.cs:260` gives `SyncRunner`; `using Autonomics.Sync;` added (E5).
- Every other construction passes `TimeSpan.Zero` — met: E5 grep; the six `GarminConnectClientTests` sites (88, 357,
  382, 614, 895, 901) plus `GarminConnectClientMockGarminTests.cs:247`; build green proves none missed (E2 shows the
  build even catches an unused field).
- Defect 2 red test: content as in the brief; red first without the `Task.Delay` block — met: content matches; E2/E3
  show it fails without the delay (`beforeDelay` 3→4); the literal red recipe needs the neutered condition to compile
  (E2), as the implementer reported.
- Both `--filter-class` commands green — met: ran at HEAD in the main checkout: `*GarminConnectClientTests` 80/80,
  `*GarminConnectClientMockGarminTests` 27/27, 0 failed.
- Falsifier experiments (a)-(c) — met: E1 (a), E2/E3 (b), E4 (c); the DI line read at E5.
- SPA: none, no shot changes — met: `git diff --stat BASE..HEAD` touches only the five Scope files; no PNGs.
- `make check` then `make check-task` green — met per the implementer's claim (GREEN before each commit); the falsifier
  does not re-run `make check` or run `check-task` (the implementer's gate after this GO); the two test filters above
  were re-run green.
### Observations
- The brief's literal red recipe for defect 2 ("add the parameter, the field and the call-site arguments but not the
  `Task.Delay` block") cannot compile under AnalysisMode=All: IDE0052 rejects the never-read field (E2). Red must be
  shown with the field kept read (E3). A defect in the brief's recipe, not in the implementation; the implementer
  reported it.
- The brief's construction-site line numbers 562, 843, 849 are Base numbers; at HEAD they are 614, 895, 901 — the same
  six sites.
### Not reviewed
- `make check` / `make check-task` full runs (falsifier does not re-run them); the Base red run was shown by equivalence
  (E1 restores the exact Base body against the new test) rather than by checking out Base.
