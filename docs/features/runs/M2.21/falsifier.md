# M2.21 — falsifier

## Round 1 — ab834597 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M2.21 I mutated GarminSessionService.cs four ways and ran
`dotnet test src/Autonomics.Tests --filter-class '*GarminSessionServiceTests'` after each: (M1) lockout `<` to `<=`,
expected the 15-minute boundary to go red: 2 red (RateLimited, Blocked); (M2) dropped `Blocked` from the lock
trigger: 1 red (Blocked); (M3) AggregateException walked through its first inner only, not flattened: 1 red
(AggregateDb); (M8) `_pending = null` moved in front of the Connected refusal, so a refused login while Connected
throws away an unsaved rotated token set: 0 red, 40 pass (see Observations). Implementer's own undo-experiment
covers the Connected check and InfrastructureCause; I did not repeat those.
### Findings
none blocking.
### Done-when
- GarminSessionServiceTests new cases — met: 40 pass at HEAD; refusal theory covers InvalidCredentials, RateLimited,
  MfaRequired + 5 min + GetStateAsync, with LoginCalls 0, Writes 0 and a full row snapshot (status, both ciphertexts,
  clientId, expiry, lastError, UpdatedAt); verify refused with VerifyCalls 0; RateLimited and Blocked lockout with
  LoginCalls 1 inside and 2 exactly at LoginCoolDown (M1 proves the boundary); KeyRing theory (Db, Timeout, Io,
  Socket, DbException two levels under InvalidOperationException/AggregateException) gives
  Unavailable("KeyRingUnavailable"), row untouched, next call Granted.
- UnreadableTokensShouldExpireAsync unchanged — met: only context in the diff, passing.
- GarminWireTests AlreadyConnected 409 already-connected — met: 18 pass.
- LoginShouldDropAPendingRotationAsync rewritten (row set Expired after the failed save) — met, point kept.
- API.md row and GARMIN.md §2 prose (refusal, in-memory 15-minute lockout cleared by restart, KeyRingUnavailable vs
  TokensUnreadable, recovery path via GetAccessAsync) — met.
- ComponentTests '*GarminAuth*' — 50 pass. `make check` / `make check-task`: implementer's to run after the stamp.
- Scope: diff touches only the files listed in the brief's Scope; no suppression added; SPA untouched (unknown problem
  types fall back to the title in garminLogin.ts, as the brief says).
### Observations
1. M8 survives: no test pins that a refused login/verify while Connected keeps `_pending` (an unsaved rotated set,
   the only valid token). The code is right today (`_pending = null` runs only after a Garmin call); a test seeding a
   failed save, then a refused login, then `GetAccessAsync` saving the pending set would lock it.
2. Test `FlakyProtector.Cause()`: the `Unrelated` arm throws NotImplementedException, so the "unrelated inner" case
   only works because `Unprotect(string)` homogenises it into a CryptographicException with that inner; the `_ =>`
   arm is dead. Works, but reads as accidental.
### Not reviewed
A real Data Protection ring backed by a failing EF repository (relied on the brief's experiment for the exception
shape); a concurrent-request test of the gate ordering (read by inspection: both checks are under `_gate`).
