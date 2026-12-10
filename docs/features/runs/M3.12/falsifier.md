# M3.12 — falsifier

## Round 1 — b453b644 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree `falsify-M3.12` I (1) deleted `app.UseExceptionHandler()` from the non-Development branch
and ran `ProblemDetailsComponentTests`; I expected red; it went red (the exception propagated through TestServer, as
at BASE). (2) I made `AddProblemDetails` write the secret string into `Detail`; I expected the leak assertion to go
red; it did (`body should not contain`), so the no-leak check is live. (3) I added a throwaway test with
`UseEnvironment("Development")` and the same throwing context factory; I expected the developer exception page; it
answered 500 `text/html` with the "Internal Server Error" developer page holding the exception message. All mutations
reverted; the full component suite on clean HEAD: 379 total, 378 passed, 1 failed (only
`BodyMeasurementsComponentTests.UploadShouldStoreTheSpanOfTheFileItselfAsync`, which still expects a rethrow; a995fb35
on main changes it to expect 500, as Amendment 1 says).
### Findings
none
### Done-when
- Red test first, Production throwing route gives 500 `application/problem+json`, `status: 500`, no message or stack
  trace — met: new test asserts all four (status, media type, `status` field, no secret / type name / " at "); red when
  the handler is removed (experiment 1); environment is Production via the shared factory
  (`UseEnvironment(Production)`).
- Existing ProblemDetails tests (404 unknown route, reprocess-integrity, FitIndex 400/413) pass unchanged — met: full
  component run, only the Amendment-1 test fails; the reprocess "other failure" test was reworded as Amendment 1 allows.
- Development still shows the developer exception page — met: experiment 3 (500 text/html developer page with the
  message); code keeps `UseDeveloperExceptionPage` in that branch. No committed test pins it (brief does not ask one).
- `make check`, check-task, report, end-task — not mine to run; scope matches (`git diff --stat`: Program.cs, new
  ProblemDetailsComponentTests.cs, ReprocessComponentTests.cs only that test).
### Observations
- With `CustomizeProblemDetails` reading `c.Exception?.Message`, the exception was not surfaced in the body, so the
  exception is not exposed through that hook in this path; irrelevant to the fix, noted only to explain experiment 2's
  use of a literal.
- `ReprocessComponentTests` uses `ContentType!` where the new test uses `ShouldNotBeNull()`; style only.
### Not reviewed
`make check-task`; Garmin startup-test flake mentioned in the claim (not seen in my run).
