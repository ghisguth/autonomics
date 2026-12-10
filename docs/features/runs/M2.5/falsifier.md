# M2.5 — falsifier

## Round 1 — 06412ea (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` I changed
`AddAutonomicsGarminAuth` to bind `"Garmin:BaseUrlz"` instead of `GarminBaseUrls.Section`. That makes the factory's
`Garmin:BaseUrls:* = https://unused.invalid` settings do nothing, so `GarminAuthClient` gets the real Garmin hosts. I
expected at least one component test to go red. Nothing did: `dotnet test src/Autonomics.ComponentTests` passed
215/215. A throwaway probe that resolves `GarminBaseUrls` from the factory failed with the mutation
(`urls.Sso.Host` was `"sso.garmin.com"`) and passed at HEAD, so the binding works today but no test pins it. Other
mutations: (B) `AddTransient` for `IGarminAuthClient` turned `AuthClientShouldBeOneInstanceAsync` red, so it was killed.
(C) Dropping `access_expires_at IS NULL` from the tokens CHECK turned
`TokensCheckShouldRejectTokensOutsideConnectedAsync("access_expires_at = now()")` red, so it was killed. (D) Removing
`refresh.Length == 0 ? null :` in `TryOpen` left 58/58 unit tests green. That is an equivalent mutant: M2.3's client
rejects a null or empty refresh token alike, with no request sent.

### Findings
1. The `.invalid` safety net has no proof. The brief makes `Garmin:BaseUrls` the only thing keeping tests away from
   real Garmin, and the binding in `src/Autonomics/GarminAuth/GarminAuthServiceCollectionExtensions.cs:28` is new code
   in this task. Breaking it (wrong section, or dropping the line so the `?? new GarminBaseUrls()` defaults apply)
   leaves the whole suite green. M2.8/M2.9 also depend on this binding to point the local deployment at MockGarmin. —
   a `sed` that changed the section name to `Garmin:BaseUrlz`, then the component tests
   → 215/215 green. — Smallest fix: in `AuthClientShouldBeOneInstanceAsync` (or a sibling component test), resolve
   `GarminBaseUrls` from `factory.Services` and assert that `Sso`, `DiAuth` and `ConnectApi` all have host
   `unused.invalid`. Asserting on the `GarminAuthClient` instance's URLs instead also covers the factory lambda.

### Done-when
- Failing-example greps and the oauth1 grep: met. The oauth1 and refresh_expires_at grep over `db` and DATA-MODEL.md
  prints nothing and exits 1. `git grep -n NotConfiguredGarminClient -- src` prints nothing and exits 1.
  `git grep -n -E "garmin_auth_state|IGarminSession" -- db src | wc -l` → 21 (migration, mapping, store, seam,
  service, tests).
- `SchemaMappingTests` lists `garmin_auth_state`: met (diff shows it added to the list; unit tests 58/58 in my
  worktree).
- `GarminSessionServiceTests` with all named tests: met. The names are present; I spot-read
  `SecretsShouldNeverReachStateOrLogsAsync`, which proves every sentinel reached the fake before it asserts absence.
  I did not re-run the implementer's 12 mutations one by one.
- `GarminAuthStateComponentTests` (5 tests on Postgres): met; 215/215 at HEAD (216/216 with my probe). Mutations B and C
  were killed.
- Factory `.invalid` URLs and `WithoutDatabase` removals: met as edits, but unproven (Finding 1).
- No `deploy/`, `tools/` or `ClientApp/` in the diff: met (`grep` exit 1).
- `make check` green: claimed. `make check-task`: not yet run (the implementer runs it after GO).

### Observations
- `.editorconfig` is outside the brief's Touch list. The edit adds `GarminAccess` to the existing CA1034 section, as
  the nested-union shape the brief prescribes needs. That is fine, but the report should name it.
- `StatusText(GarminAuthStatus.NotConfigured)` throws `NotImplementedException`. `ArgumentOutOfRangeException` (or one
  shared arm) would say "never stored" better.
- Write failures inside `GetAccessAsync` on the Rejected, TokensUnreadable and stale-MFA paths propagate as exceptions,
  not as `Unavailable`. The brief does not specify this case. M2.7 should treat a thrown exception as a failed run.
- Commit f0d77db does not build on its own (the deletions were staged early). The implementer already declared this.

### Not reviewed
- I did not re-run the implementer's 12 unit-test mutations myself. I also did not review the doc prose beyond the
  headings and the column table.

## Round 2 — f608a00 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree at f608a00 I re-applied the round-1 mutation: `AddAutonomicsGarminAuth` binds
`"Garmin:BaseUrlz"`, not `GarminBaseUrls.Section`. I expected the new test to fail. It did:
`GarminBaseUrlsShouldComeFromConfigurationAsync` failed (`should be "unused.invalid"`), 1 of 216. Then I mutated the
new test's target a second way: the client factory lambda builds `new GarminBaseUrls()` and ignores the bound
singleton. That mutation survived (216/216 green), as recorded under Observations.

### Findings
none. Finding 1 of round 1 is fixed: the binding of `Garmin:BaseUrls` is now pinned by a test.

### Done-when
- Unchanged since round 1, all met. f608a00 adds one test and touches no production code
  (`git diff --stat 06412ea..f608a00` shows only `GarminAuthStateComponentTests.cs`). `make check-task` is still the
  implementer's to run.

### Observations
- The new test pins the `GarminBaseUrls` singleton, not the URLs the `GarminAuthClient` instance actually holds. If the
  one-line factory lambda bypasses the singleton (`new GarminBaseUrls()`), every test stays green. The lambda visibly
  resolves the singleton today, so this does not block. If M2.8/M2.9 add a login route, a test that drives the real
  client in the factory and expects a transport failure to `unused.invalid` would close the gap.

### Not reviewed
none beyond round 1's list.
