# M2.17 — falsifier

## Round 1 — 285fcb4 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I added a probe test to `GarminAuthClientTests` (worktree only) that disposes the client, then calls
`LoginAsync` with an MFA reply so `MfaChallengeStore.Park` throws `ObjectDisposedException`, and asserts the session's
handler was disposed (`DisposeCount == 1`); I expected the "pure refactor" to keep BASE behaviour. It passes at BASE
0f34875 and fails at HEAD 285fcb4 (`DisposeCount should be 1 but was 0`): the session now leaks when `Park` throws.
Also: deleting `session = null;` turns `LoginShouldParkTheSessionWhenMfaIsRequiredAsync` red (DisposeCount 1); restoring
one fluent `new StubHandler().Enqueue(...)` in `DiTokenClientTests` fails the build with CA2000 (DiTokenClientTests.cs
21,20); renaming `RecordedRequest.Endpoint` back to `Url` fails with CA1054 and CA1056. The guards are real.

### Red record (CA1034, section removed, code at BASE 0f34875)
Reproduced in the throwaway worktree with `dotnet build src/Autonomics.Garmin`:
```
src/Autonomics.Garmin/Auth/GarminAccess.cs(12,23): error CA1034: Do not nest type Granted.
src/Autonomics.Garmin/Auth/GarminAccess.cs(19,23): error CA1034: Do not nest type Denied.
src/Autonomics.Garmin/Auth/GarminAccess.cs(23,23): error CA1034: Do not nest type Unavailable.
src/Autonomics.Garmin/Auth/GarminLoginResult.cs(14,23): error CA1034: Do not nest type Connected.
src/Autonomics.Garmin/Auth/GarminLoginResult.cs(22,23): error CA1034: Do not nest type MfaRequired.
src/Autonomics.Garmin/Auth/GarminLoginResult.cs(30,23): error CA1034: Do not nest type Failed.
src/Autonomics.Garmin/Auth/GarminRefreshResult.cs(12,23): error CA1034: Do not nest type Refreshed.
src/Autonomics.Garmin/Auth/GarminRefreshResult.cs(19,23): error CA1034: Do not nest type Rejected.
src/Autonomics.Garmin/Auth/GarminRefreshResult.cs(24,23): error CA1034: Do not nest type Transient.
```

### Findings
1. Silent behaviour change in `GarminAuthClient.LoginAsync`: `session = null;` now runs before `_challenges.Park(...)`,
   so when `Park` throws (`ObjectDisposedException` once the client/store is disposed) the session is neither parked
   nor disposed. At BASE the `parked` flag was set only after `Park` returned, so the `finally` disposed it. The brief's
   amendment prescribed this ordering, but the claim is "no behaviour change" and the regression is provable — probe
   test above (passes at BASE, fails at HEAD). Smallest fix (verified in the worktree: analyzers clean, no CA2000;
   the probe and all 24 `LoginShould*` tests pass): call `Park(session, ...)` and then `session = null;` (drop
   `toPark`), and add the probe as a regression test (dispose the client, MFA reply, expect
   `ObjectDisposedException` and `DisposeCount == 1`).

### Done-when
- `git grep -n CA1034 -- .editorconfig` prints nothing — met (exit 1).
- Amendment grep `CA1034|CA1054|CA1056|DiTokenClientTests|StubHandler` on `.editorconfig` — met (exit 1).
- `git diff 0f348759.. -- .editorconfig` only removes lines — met (0 added lines); `git diff 0f348759..` adds no
  `pragma warning disable`, `SuppressMessage`, `NoWarn` or `severity` line — met.
- No `#pragma warning` in the four Garmin/Testing paths — met (`git grep -n "pragma warning"` exits 1).
- Red first — met: reproduced above.
- Every commit compiles on its own — met: `dotnet build Autonomics.slnx` in a worktree at 999a345, c3c60d6, 9cded25,
  285fcb4: exit 0, 0 errors each. (`make check` per commit not re-run by me.)
- Separate commits `garmin: ...` (code move) and `build: ...` (`.editorconfig`) — met; extra `garmin:`/`tests:` commits
  for the amendment items.
- Top-level cases named as in the amendment, one per file, base ctors `private protected` — met.
- Callers in `tools/Autonomics.GarminProbe.Tests/` — no change needed (positional arguments only); the solution builds.
- CODE + TASK GO, `make check-task`, report, `make end-task` — pending (CODE NO-GO above).

### Observations
- `ToString` of `GarminAccessGranted`, `GarminLoginConnected`, `GarminLoginMfaRequired` and `GarminRefreshRefreshed`
  now prints the new type name (the claim lists three; it is four). Nothing asserts or parses these strings.
- `TestHost` in `GarminAuthStateComponentTests` keeps a one-line static `CreateHost` that only forwards to `new(...)`;
  it could be inlined.
- Building a worktree under `/tmp` must use the `/private/tmp` path, or the `.editorconfig` is not applied (SA1633 and
  friends fire): a harness hazard, not this task's.

### Not reviewed
Component tests and `src/Autonomics.Tests` were not re-run by me (trusted the claimed 78 passed); `make check` per
commit not re-run.

## Round 2 — a325cbb (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I put the round-1 defect back in a325cbb in my worktree (`var toPark = session; session = null;` before
`Park`). I expected the new `LoginShouldDisposeTheSessionWhenParkingItFailsAsync` to go red, and it did
(`DisposeCount should be 1 but was 0`). I then deleted the `session = null;` that now follows `Park`, and
`LoginShouldParkTheSessionWhenMfaIsRequiredAsync` went red. So both directions of the ownership hand-off are
pinned by a test.

### Findings
none. Round-1 finding 1 is fixed: `Park(session, ...)` runs first and `session = null;` comes after it returns. The
new regression test is the round-1 probe.

### Done-when
- Round-1 items still hold at a325cbb: `dotnet build Autonomics.slnx` exit 0 with analyzers on, so there is no CA2000
  without a suppression. `git diff 0f348759..` adds 0 lines that match `pragma warning|SuppressMessage|NoWarn|severity`.
  `dotnet test --project src/Autonomics.Garmin.Tests`: 230 succeeded, 0 failed.
- Pending (the implementer's steps): stamp, `make check-task`, report, `make end-task ID=M2.17`.

### Observations
none new (round-1 observations stand).

### Not reviewed
I did not re-run `make check` at a325cbb myself. The diff since round 1 is only the two files above and the
registry note.
