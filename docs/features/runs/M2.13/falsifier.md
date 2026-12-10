# M2.13 — falsifier

## Round 1 — 6f1c8995d616130ff13fd6977800e6da652d9b77 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` I applied 17 of my own mutations to
the production code, separate from the implementer's 23, one at a time with analyzers off so each one compiled. I
expected each to turn a test red. 16 did:
refresh expiry `>=` -> `>` (TokensShouldExpireWithTheClock, LifetimesShouldFollowTheAuthSettings); refresh
client-id check dropped (RefreshShouldRejectAnUnknownTokenAndAnotherClientId); exchange consumes the ticket on a
`service_url` mismatch (ExchangeShouldRejectUnknownUsedAndMismatchedTickets); a wrong MFA code consumes the challenge
(VerifyWithAWrongCodeShouldKeepTheChallenge); MFA expiry 30 -> 29 days (ExchangeOfAnMfaTicketShouldAddTheMfaKeys);
access token stored until exp+1 s (TokensShouldExpireWithTheClock); cookie `Secure` (5 tests); default `mfaMethod` sms
(MfaLogin parity); `error-429` default status 429 (Error429Body...); `AuthPatch.IsValid` always true
(AuthSettingsShouldBePartiallyUpdatableAndValidated); Basic id != form `client_id` check dropped
(TokenEndpointShouldRejectABadClient); login-path exemption moved before the scenario check (7 tests); unknown
`body` accepted (ScenarioShouldNeedAStatusOrAKnownBody); JWT `exp` fixed at +86400
(LifetimesShouldFollowTheAuthSettings); RevokeAll keeps refresh tokens (RevokingSessionsShouldKillIssuedTokensOnly);
an MFA ticket bound to the wrong service (2 tests). One mutation survived: skipping the verify route's query check.
That check is outside the contract table, so this is an Observation, not a finding.
I also ran HEAD's tests against BASE's production code: 36 of 103 failed. That count is every new test, the parity
tests included.
### Findings
none
### Done-when
- Every contract-table row has a raw-HTTP test (statuses, exact key sets, JWT claims,
  `exp - iat == expires_in == 86400`): met. The cases are in SsoLoginTests and DiTokenTests, and the mutations
  above confirm each row's key line is pinned.
- Rotation, expiry via FakeTimeProvider (access 401 after exp, refresh 400 after its lifetime, verify 401 after 5 min),
  `DELETE /mock/auth/sessions`: met (RefreshShouldRotate, TokensShouldExpireWithTheClock,
  VerifyShouldFailAfterFiveMinutes, RevokingSessionsShouldKillIssuedTokensOnly).
- Scenarios (429 with Retry-After once, then normal; cloudflare; error-429): met (ScenarioBodyTests).
- Probe parity with `HandleCookies = true, AllowAutoRedirect = false`, every outcome listed in the brief: met
  (ProbeParityTests, 8 cases. It uses the factory's in-memory client only, never `ProbeHandlerFactory`).
- New tests fail on BASE: met. HEAD's tests against BASE's production code give 36 failed of 103. GARMIN.md §1.1 and
  §6: met (the contract table, defaults and admin routes are present).
- `make check`: met. I ran it and got `check: GREEN`. `dotnet test tools/Autonomics.MockGarmin.Tests` gives total 103,
  succeeded 103. `make check-task` is the implementer's step.
### Observations
- `POST /mobile/api/mfa/verifyCode` answers 400 `invalid_request` when `clientId` or `service` is wrong. No test pins
  this, so the mutation survived. It is not a contract-table row; §6 only says "(same query)".
- `BasicClientId` takes a Basic value with no `:` as an empty id, which then gets `invalid_client`. That is acceptable,
  but the behaviour is undocumented.
- `AuthState._accessTokens` grows until `DELETE /mock/auth/sessions`. This only matters for a long-lived mock.
- `Program.cs` also registers `AuthState`. The brief says "only to map them", but the DI registration is necessary.
### Not reviewed
I did not check concurrency under real parallel load beyond reading the single-lock design. The nested `lock (_gate)`
in Verify -> IssueTicket relies on `System.Threading.Lock` being reentrant, and the MFA tests exercise that path.
