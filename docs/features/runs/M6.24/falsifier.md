# M6.24 — falsifier

## Round 1 — b561c52e (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I tried to break the fix six ways in a scratch worktree
(`/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.24`, built cold, physical path).
1. **Revert the Connected-case keep-pending fallback** (delete the `try`/`catch (DbException)` +
   `_pending = connected.Tokens` + `LogLoginSaveFailed`, restore the bare `await WriteAsync(...)`):
   `dotnet test src/Autonomics.Tests --filter-method "*ALoginWithAFailedWriteShouldKeepTheTokensPendingAsync*"` →
   **failed 1/1** (`state.Status should be Connected but was Expired`). The test has teeth.
2. **Delete only the `GetStateAsync` flush** (keep the catch): same test → **failed 1/1** (`state.Status` Expired). The
   status-read flush is load-bearing.
3. **Delete only the `TransitionAsync` flush** (keep the catch + GetState flush):
   `--filter-class "*GarminSessionServiceTests"` → **failed 2/42**
   (`ASecondLoginShouldPersistAPendingRotationWithoutCallingGarminAgainAsync` and
   `LoginShouldDropAPendingRotationAsync`). The second-login flush is load-bearing.
4. **Delete the `AddExceptionHandler<DatabaseExceptionHandler>()` registration** in `Program.cs`:
   `dotnet test src/Autonomics.ComponentTests --filter-method "*DbOutage*"` → **failed 15/16** (each route answered
   `500 InternalServerError` instead of `503`; the 1 passing is the `// passes-at-base:` `/api/status` guard). The
   registration is what flips the outage to 503.
5. **Over-map probe** (make `IsDatabaseFailure` match every exception via `is object`): the mutation does not compile
   under the strict analyzers (CS8602 / IDE0150), so I could not run it. Over-mapping is instead refuted by the two
   green tests at HEAD with the handler registered: `DbException`→503 (DbOutage 16/16) while a non-DB
   `InvalidOperationException`→500 (`ProblemDetailsComponentTests` 1/1). The handler demonstrably discriminates.
6. **Development-environment probe** (throwaway test booting the factory with `UseEnvironment(Development)`, then
   `GET /api/throttle` against the unreachable DB): answers **500** `application/problem+json` with the developer body
   (`title:"Npgsql.NpgsqlException"`, `detail` = driver message) — **not** the new 503. Re-ran with the registration
   removed: byte-identical 500. So `AddExceptionHandler` is inert in Development (no `UseExceptionHandler()` there); the
   brief's "leave Development" holds. Throwaway test and all mutations reverted; worktree `git status --porcelain` empty
   before this round.

I also re-ran the Done-when commands at HEAD in the main tree: `GarminSessionServiceTests` **42/0**, `DbOutage`
**16/0**, `ProblemDetailsComponentTests` **1/0**, `EveryControllerRouteShouldBeInTheOpenApiDocumentAsync` **2/0**,
`EveryDatabaseRouteWithoutADatabaseShouldAnswer503Async` **46/0**.

### Findings
1. **[INFERENCE] Cancelled-request edge case can still lose the issued tokens.** `GarminSessionService.cs:256` guards
   the keep-pending catch with `when (!cancellationToken.IsCancellationRequested)`, but `WriteAsync` saves with
   `CancellationToken.None` (the store call is not cancellable). If the request token is cancelled (client disconnect)
   *and* the DB write throws a `DbException`, the filter is false, the catch is skipped, `_pending` (already nulled at
   `:247`) is never re-set, and the Garmin-issued set is lost — forcing a re-login, the exact failure this task fixes.
   This is a narrow compound case (DB outage + concurrent client disconnect), it mirrors the
   `!cancellationToken.IsCancellationRequested` guard the brief's Known traps prescribe for the 503 handler, it is
   outside every Done-when item (the "answers 503 with pending tokens kept" item is the non-cancelled path, which is
   correct and proven), and the primary DB-outage path is fixed and tested. Derived from code reading; I did not run a
   dedicated cancel-during-write test. Smallest fix (if the architect wants it airtight): drop the `when` clause —
   `catch (DbException)` already excludes `OperationCanceledException`, so a plain catch would keep the set even when
   the request was cancelled, while the handler's own cancellation guard still keeps a cancelled request from becoming a
   503.

### Done-when
- GarminSessionServiceTests + DbOutage green — **met**: re-run at HEAD, 42/0 and 16/0. (The brief's literal
  `--filter-method <ClassName>` forms run zero tests under MTP; the Amendment's `--filter-class "*…"` / wildcard forms
  are the working ones and are what I ran.)
- Every controller route 503 on a runtime DB throw, demonstrated by DbOutageComponentTests (not only the startup-null
  path) — **met**: DbOutage demonstrates 15 routes (14 GET + POST reprocess) across every DB-backed controller at
  runtime; the unchanged startup-null path still 503s on all 46 DB routes (46/46). The runtime demonstration is a subset
  (POST login/mfa/fitindex/settings-write are not exercised at runtime), but the handler is global middleware and no
  controller catches `DbException` (the only catches are `ProjectionIntegrityException`,
  `BadHttpRequestException`, `InvalidDataException`, `FitIndexCsvException`, `ArgumentException`, and the post-save
  catch-up-sync swallow in `GarminAuthController.StartCatchUpAsync`), so those routes reach the handler too.
- Login/MFA whose write fails answers 503 with pending tokens kept; next GetState/GetAccess saves them, no second login
  — **met** (Amendment reading: `LoginAsync` rethrows the `DbException` → handler 503s; the body's "LoginAsync returns
  Connected" is superseded): `ALoginWithAFailedWriteShouldKeepTheTokensPendingAsync` asserts `LoginAsync` throws
  `TestDbException`, the next `GetStateAsync` reports `Connected`, `LoginCalls == 1`, and the row holds
  `login-access`/`login-refresh`; `ASecondLoginShouldPersistAPendingRotationWithoutCallingGarminAgainAsync` asserts the
  flush persists the rotation and the second login is `AlreadyConnected` with zero SSO calls. Mutations 1–3 confirm both
  fail without the fix.
- API.md runtime-503 sentence near :71 + corrected reprocess line :98 — **met**: both present in `b561c52` and accurate
  (the sentence states a fixed title and no detail; the reprocess line now names the database-error 503 case and leaves
  other failures as unhandled 500).
- A test that fails on Base and passes after (named, with project), red first — **met**:
  `GarminSessionServiceTests.ALoginWithAFailedWriteShouldKeepTheTokensPendingAsync` (in `src/Autonomics.Tests`); claim
  shows it red at Base, and my mutations 1–2 make it red at HEAD, so it genuinely fails without the change.
- Falsifier experiment in a scratch worktree (revert fallback → test red; revert registration → DbOutage red) — **met**:
  that is exactly experiments 1 and 4 above, run in my worktree only; the main tree was never mutated.
- SPA: make visual green, no shot changes — **met** by inspection: the diff touches no `ClientApp/` file and
  adds/changes/deletes no PNG under `ClientApp/visual/baselines/`, so no shot can change; `make visual` is accepted from
  the claim (not re-run — the SPA is byte-unchanged).
- make check then make check-task green — **met per claim** (`make check` check=0 before each of the four commits; not
  re-run, the skill forbids redoing what it checks). `make check-task` runs after the stamp (the implementer's gate), by
  design.

### Observations
- Scope: the diff touches the brief's six files plus the Amendment-sanctioned new
  `src/Autonomics/Middlewares/DatabaseExceptionHandler.cs`. It also touches
  `src/Autonomics.Tests/GarminAuth/FakeGarminAuthStore.cs` (named in the brief's Reuse list) and adds
  `src/Autonomics.Tests/GarminAuth/TestDbException.cs` — a new file not in the literal Touch list and not named by the
  Amendment. It is test-only and mechanically forced: the brief requires reusing `TestDbException` and
  `FakeGarminAuthStore.FailNextWrite`, but `TestDbException` was a `private` nested class the store could not reference,
  and `FailNextWrite` must throw a real `DbException` for the `catch (DbException)` to be exercised, so the class had to
  move to namespace level (SA1402 one-type-per-file). No production file outside the brief is touched; no controller,
  `Autonomics.Garmin/`, `wireContract.json` or SPA file changes. I read this as within the brief's intent, not scope
  creep.
- No new/widened analyzer suppression anywhere in the diff (no `#pragma warning disable`, `NoWarn`, `[SuppressMessage]`,
  or `.editorconfig` change; the only `#pragma` — CA1031 in `TrySaveAsync` — is pre-existing and outside the diff). No
  real external API host hardcoded (the factory uses `unused.invalid`, test-only). No personal data in fixtures
  (sentinels: `dev@example.com`, `PASSWORD-SENTINEL`, `client-sentinel`).
- The login-save-failure log path (`LogLoginSaveFailed`) is not exercised by `SecretsShouldNeverReachStateOrLogsAsync`
  (that test does not arm `FailNextWrite`); the warning is a fixed `LoggerMessage` template plus the `DbException`, so
  it carries no token material by construction. `ALoginWithAFailedWrite…` asserts a Warning line is present but does not
  assert it is token-free. Informational only.
- There is no single end-to-end component test showing `POST /api/auth/garmin/login` answering 503 on a failed write;
  the behaviour is composed from the unit test (LoginAsync rethrows a `DbException`) and the handler tests
  (`DbException`→503). The controller does not intercept, so the composition is sound. Informational only.

### Not reviewed
- `make check` / `make check-task` / `make visual` were not re-run (skill forbids redoing the gate; SPA byte-unchanged).
- The cancellation edge case in Finding 1 was reasoned from code, not demonstrated by a running test.
- The 8 POST/PUT DB routes not exercised by DbOutage at runtime
  (login/mfa/fitindex-uploads/settings-write/hr-zones-write/sync-trigger) rely on the global-handler +
  no-controller-catch argument rather than a per-route runtime assertion.
