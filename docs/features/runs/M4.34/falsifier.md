# M4.34 — falsifier

## Round 1 — 1f5c0871 (first pass)
**CODE:** GO
**Class:** ->
**TASK:** GO
**Experiment:** I mutated each production hunk (cf check inverted in `GarminResponse.IsOutage`, `blockStep` capture
dropped in `DiTokenClient`, `IsRefusal` reverted to any 4xx, `Outage` arm removed from `RefreshStop.KindOf`, wire
problem retyped, lockout pattern narrowed, both SPA map entries deleted) and ran each guard's tests; every mutation
went red on exactly the new rows, and inlining `Classify`'s condition (undoing the reuse) stayed 81/81 green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Invert the cf check in `IsOutage` | fix: GarminResponse.cs:98 | caught: 10 auth-client + 4 Connect rows red |
| E2 | Drop the `blockStep` capture in `ExchangeAsync` | fix: DiTokenClient.cs:63 | caught: both StayBlocked tests red (17/19) |
| E3 | Revert `IsRefusal` to any 4xx | fix: GarminAuthClient.cs:106 | caught: the 3 F-011 rows red |
| E4 | Remove the `Outage` arm from `RefreshStop.KindOf` | Done-when 2 | caught: exactly the 3 Outage sync rows red |
| E5 | Wire `Outage` problem type -> `garmin-down` | fix: GarminWire.cs:44 | caught: the wire Outage row red (18/19) |
| E6 | Drop `Outage` from the login lockout pattern | fix: GarminSessionService.cs:250 | caught: the lockout Outage row red (44/45) |
| E7 | Delete the SPA `Outage` and `outage` map entries | Done-when 4 | caught: both new SPA rows red (30/32) |
| E8 | Inline Classify's condition (undo the reuse) | fix: GarminConnectSession.cs:183 | equivalent: 81/81 green, pure extraction |
| E9 | Narrow `Failure`'s HTML arm to `status >= 500` | bug class: GarminResponse.cs:89 | caught: 3+2+2 rows red across 3 classes |
### Findings
none
### Outside the change
none
### Done-when
- HTML 5xx w/o cf -> Outage on refresh/login/MFA/exchange; cf or HTML 4xx Blocked; JSON/plain 5xx Unexpected;
  429 RateLimited — met: `dotnet test src/Autonomics.Garmin.Tests` 298/298 at clean HEAD in the falsify worktree;
  every clause has a row (E1, E2, E9 prove they bite); F-011 rows red at BASE as the claim records.
- Sync ends failed "Outage at refresh" + 30-min cool-down, proved by `InlineData("Outage")` on the three
  SyncComponentTests theories, each red at Base — met: rows in the diff; E4 shows exactly those three rows depend
  on the new arm; HEAD 83 green is the claim's run (make check green).
- `GarminWire.ProblemFor(Outage)` -> garmin-outage row; login cool-down covers Outage with a row — met:
  `dotnet test src/Autonomics.Tests` 290/290; rows pinned (E5, E6 prove they bite); component rows added for
  login, mfa and status in GarminAuthComponentTests.
- SPA rows for the Outage reason and outage message; make visual green; no baseline PNG — met: vitest 69/69
  (ReauthBanner, GarminLoginOverlay, syncError) at clean HEAD; `git diff --stat` shows no PNG; make visual is
  the claim's run.
- GARMIN.md last sentence replaced; refresh section names `<RateLimited|Blocked|Outage>`; RefreshStop doc
  comments say the same — met: grep shows the new sentence with "Outage at refresh" (GARMIN.md:304), old
  sentence count 0; RefreshStop Step const, both KindOf returns and the class summary name all three.
- GarminProbe stdout unchanged (ProbeParityTests green) — met: `dotnet test tools/Autonomics.MockGarmin.Tests`
  107/107 in the worktree.
- make check then make check-task green — make check: claim's run green (not re-run per the skill);
  make check-task: pending, the implementer's step after this GO.
### Observations
- The F-011 predicate is shared with the DI exchange, so a non-JSON 4xx on di-exchange now yields
  `GarminLoginFailed(Unexpected)` (wire "unexpected") instead of Rejected ("rejected"); both are 502. This
  follows from the Amendment 2 single predicate and GARMIN.md:103-104 (refusals are JSON-only), and no test
  pinned the old shape; the report's behaviour section should name it next to item (3), which describes only
  the di-refresh side.
- Amendment 1 wording check: atStep.Outage at "refresh" reads "Garmin answered refresh with an HTML error page
  (Garmin is down); Garmin calls stop for 30 minutes." — natural; per the Amendment the note belongs to the
  report, no row needed (syncError.ts out of Scope).
- Experiment mechanics: E1's first form (deleting the cf term) is blocked by IDE0060, so the inverted check was
  used; the test run against the stale binary from that failed build was discarded and not counted.
### Not reviewed
- Full ComponentTests suite and GarminAuthComponentTests not re-run at HEAD (claim: 43 green; make check green);
  make check and make visual not re-run per the skill; red-at-BASE outputs taken from the claim (no BASE
  rebuild); syncError.test.ts read only (out of Scope).