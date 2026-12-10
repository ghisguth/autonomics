# M2.22 — falsifier

## Round 1 — a290e4e2 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M2.22):** GO
**TASK (M2.23):** GO
**Experiment:** In `worktrees/falsify-M2.22` I made three changes and ran the tests after each. (a) I dropped
`Stopped?.Refresh` from `OpenAsync`'s `GarminConnectFailed`. I expected the new Garmin unit theory to fail, and all 3
cases failed on `failed.Refresh should be`. (b) I made `SyncService` pass a null refresh to `RefreshStop.KindOf`.
I expected the new cool-down component theory to fail, and both cases failed (RateLimited and Blocked: 2 failed, 3
passed). (c) I put back `uri.Host` without `TrimEnd('.')` in the validator. I expected the trailing-dot cases to fail,
and exactly 3 of 19 failed (`garmin.com.`, `sso.garmin.com.`, `SSO.Garmin.COM.`). After I reverted all three, HEAD
was green: Garmin.Tests 246/246, the AtOpen component tests 5/5, and the validator tests 19/19.
### Findings
none
### Done-when
- M2.22 red test for RateLimited/Blocked gives `"<reason> at refresh"`, and a second trigger is `skipped`/`CoolingDown`.
  Met: `RefreshBlockAtOpenAfterAnUnauthorizedProfileShouldCoolDownAsync` checks the error, `CoolingDown` and
  `OpenCalls == 1`. The session side is covered by
  `AnUnauthorizedSocialProfileWhoseRefreshIsUnavailableShouldCarryTheAnswerAsync`.
  Both go red under mutations (a) and (b).
- M2.22: any other reason still gives `Unauthorized at open`. Met:
  `RefreshUnavailableForAnotherReasonAtOpenShouldStayUnauthorizedAsync`
  passes, and `RefreshStop.KindOf` matches names exactly (existing code).
- M2.22: the GARMIN.md section 4 known-gap sentence is gone. Met: the diff removes it. The only "Known gap" left
  (line 280) is about hard kills, which is a different topic.
- M2.23 red cases for trailing-dot hosts in Development. Met: they fail at BASE and under mutation (c), and pass at
  HEAD.
- M2.23: existing cases still pass (Production accepts, MockGarmin and the look-alike pass in Development). Met: 19/19.
- `make check` / `make check-task` / report / end-task: the implementer's job, not re-run here.
### Observations
- At BASE the M2.22 tests were red only because they did not compile (a new constructor argument), not because an
  assertion failed. Mutations (a) and (b) show the tests are behavioural, so this does not block.
- The component test sets `OpenResult` on the fake directly. The session-to-sync chain is proven in two halves (unit
  plus component), which the brief allows.
- The diff stat matches both Scopes. Nothing outside them was touched.
### Not reviewed
none
