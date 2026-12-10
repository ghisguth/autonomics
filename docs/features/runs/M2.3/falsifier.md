# M2.3 — falsifier

## Round 1 — 6bd7b14 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` I made 12 mutations of my own, one at a
time, and ran `dotnet test --project src/Autonomics.Garmin.Tests` (118 green at HEAD) after each one. 8 went red:
(A) the exchange failure mapping `IsRefusal(step)` replaced by `Outcome == Rejected` → red
`LoginShouldMapEachFailureAsync(no-access-token)`; (C) no purge in `MfaChallengeStore.Take` → red
`VerifyMfaShouldExpireAfterFiveMinutesWithoutARequestAsync`; (D) `AuthSession.Dispose` keeps the handler → 22 red
(DisposeShould..., LoginShouldConnect..., the LoginShouldMap... cases); (E) the default DiAuth host changed → 32 red;
(H) the verify JSON/status guard dropped → red `VerifyMfaShouldMapEachFailureAsync(non-json, transport)`; (I)
`expires_in` off by 1 s → red `AccessExpiryShouldFallBackToExpiresInThenNowAsync` and
`RefreshShouldComputeTheExpiryOfTheNewAccessTokenAsync`; (J) `InvalidCredentials` mapped to `Unexpected` → red stub test
and mock test. Survivors: (B) `IsRefusal` 4xx range widened to `<600`, and (K) refresh `IsRefusal` replaced by
`Outcome == Rejected`. Both are equivalent mutants, because `GarminResponse.Failure()` gives `Rejected` only for a 4xx.
(F) and (G) are covered under Observations. Each mutation was reverted and the worktree is clean.
### Findings
none blocking.
### Done-when
- Failing-example greps — met: `git grep -l -E "IGarminAuthClient|GarminTokenSet" -- src tools` lists the interface,
  client, token set, results, tests (plus the probe's PocTokenFile/ProbeRunner); `git grep -l "class DiTokenClient"`
  gives only `src/Autonomics.Garmin/Auth/DiTokenClient.cs` and `src/Autonomics.Garmin.Tests/DiTokenClientTests.cs`;
  `ls tools/Autonomics.GarminProbe/Protocol` exits 1; the `mfa_token|mfa_expiration` grep prints nothing (exit 1).
- ProbeRunnerTests diff adds only `using Autonomics.Testing;` — met. Moved DiTokenClientTests/MobileSsoLoginTests and
  ProbeParityTests: every changed line is a using, namespace, constructor argument
  (`TestEndpoints.Default`/`Endpoints`),
  `TokenSet`→`GarminTokenSet` (+ expiry argument) or `ProbeHandlerFactory`→`GarminHttpHandlerFactory`; no assertion
  removed or changed (`git diff -M 61d2a7b -- …`, inspected line by line).
- Published probe — met: publish to `/tmp/autonomics/Autonomics/fz/pub` succeeds and contains `Autonomics.Garmin.dll`;
  `dotnet …/Autonomics.GarminProbe.dll` prints `usage: garmin-probe login | garmin-probe refresh <tokens.json>`, exit 1.
- New stub tests — met: every named test is present in `GarminAuthClientTests`, `GarminTokenSetTests`,
  `GarminEndpointsTests` and `DiTokenExpiryTests` (incl. the buried JSON 429 in the verify theory, and the sentinels
  shown to go over the wire before the absence check). They use types that do not exist at Base.
- Mock-backed tests — met: `GarminAuthClientMockGarminTests` covers plain login with ConnectCheck Success, MFA
  verify `123456`, rotate then old→Rejected and new→Refreshed, wrong password and wrong code, and login 429. Green.
- Nothing under `src/Autonomics/`, `deploy/`, `tools/Autonomics.MockGarmin/` or the Makefile — met (grep of
  `git diff --name-only 61d2a7b..` empty).
- Test runs (my re-run): Garmin.Tests 118/118, GarminProbe.Tests 25/25, MockGarmin.Tests 103/103.
- `make check` / `make check-task` — check-task not run by me (the implementer runs it after this GO).
### Observations
- (F) Mutant survives: `string.IsNullOrEmpty(reply.Tokens.RefreshToken)` changed to `is null` in
  `GarminAuthClient.ExchangeAsync`. No test sends `"refresh_token":""` on the exchange. The code is correct; this is
  only an edge-case test gap.
- (G) Mutant survives: the `reply.MfaMethod ?? "email"` fallback has no test where `mfaLastMethodUsed` is missing.
- Two files fall outside the brief's Touch list but are needed. `src/Autonomics.Garmin/Autonomics.Garmin.csproj` gains
  `InternalsVisibleTo Autonomics.GarminProbe`, because PocTokenFile uses the internal `Jwt`. `.editorconfig` gains
  three scoped analyzer exceptions, each with a reason.
- Building in a worktree through the `/tmp` symlink path ignores the repo `.editorconfig` (hundreds of SA errors).
  Building through `/private/tmp/...` works. This is a tooling note and was not caused by this task.
### Not reviewed
Thread-safety of `MfaChallengeStore` under concurrent load (lock reviewed by reading only, no stress test); I did not
review GarminEndpoints/GarminBaseUrls beyond mutation E.
