# M2.12 — falsifier

## Round 1 — 8966dd6 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` I ran 14 single-line mutations of the
production code and the 65-test suite after each one. 13 went red as expected: `/mock/**` not exempt (6 red), hrv
dropped from the route table (the coverage test and 2 more red), download always serving one zip (2 red), expiry `>=`
(1), scenario count never decremented (3), `times` ignored (1), no `Retry-After` (1), no `Skip(start)` (1), the steps
route serving the heart_rate sample (1), query dates not validated (11), seeded token ignored (57), limit cap raised
(1). The rewrite using the END date instead of the start date survived (65/65 green), because no range sample has a
top-level `calendarDate` (see Observations). I also ran the mock with `dotnet run` and curl: the brief's failing
examples all answer as promised (200 with a token, 401 without, the date-segment summary path is 400 with a token, the
zip is byte-identical to the sample). Then I set the documented override `MockGarmin:SamplesPath` to a relative path
(`../../resources/samples/garmin`), expecting every route to work from it: the JSON routes and the list answer 200, but
the FIT download answers 500.
### Findings
1. With a relative `MockGarmin:SamplesPath` the FIT download fails with 500 while every JSON route works:
   `Results.File(path, …)` with a non-rooted path becomes a `VirtualFileHttpResult` and looks in the web root
   (`FileNotFoundException: Could not find file: ../../resources/samples/garmin/activities/90000000010.zip`).
   Reproduce: `dotnet run --project tools/Autonomics.MockGarmin --no-launch-profile` with
   `--urls http://127.0.0.1:5399 --MockGarmin:AccessToken=test-token` and
   `--MockGarmin:SamplesPath=../../resources/samples/garmin`, then
   `curl -H 'Authorization: Bearer test-token' http://127.0.0.1:5399/download-service/files/activity/90000000010`
   → 500, while `/hrv-service/hrv/2026-12-06` → 200. The override has no test. Smallest fix: make the root absolute
   once (`Path.GetFullPath` in `SampleStore` or in `Program.cs`) and add a test that sets `MockGarmin:SamplesPath` to a
   relative path (or at least to a copy of the samples) and downloads a zip.
### Done-when
- Every route answers 200 with the sample, `calendarDate` rewritten; bad or missing dates 400; range checks — met:
  `RouteShouldServeItsSampleAsync` (25 keys), `BadOrMissingDatesShouldBeRejectedAsync` (13 cases),
  `RangeShouldServeTheOneDaySampleForAnyValidRangeAsync`; paths re-checked against garminconnect 0.3.3 URL constants
  (`__init__.py` lines 316-465, 609, 1005, 1142, 1618, 1646, 2430). Rewrite-uses-start is untestable with the samples.
- Coverage test fails when a metrics directory has no route — met: dropping hrv turned
  `EverySampleMetricDirectoryShouldHaveARoute` red.
- Activity list order, paging, limit > 1000 is 400 — met: mutations of ordering (claimed), `Skip` and the cap all red.
- FIT download byte-identical, unknown id 404 — met with the default path (curl `cmp` identical, tests); see Finding 1
  for the override.
- Tokens: config seed, POST/DELETE, expiry via `TimeProvider`, `/health` and `/mock/**` exempt — met (mutations
  M4, M8, M18 red; boundary `expiresAt == now` is 401).
- Scenarios before the token check, `/` never intercepts `/health` or `DELETE /mock/scenarios`; 429 once, 503 twice —
  met (mutations M9, M10, M17 red; `ScenarioShouldFireBeforeTheTokenCheckAsync`).
- Tests fail on Base — met by construction (the types do not exist at BASE; the old suite had no such routes).
- GARMIN.md §3 resolved paths (no "(resolve in brief)"), socialProfile and gear, §6 admin routes — met: grep finds no
  "(resolve in brief)"; lines 104-139 and 174-184.
- `make check` then `make check-task` green — `make check` claimed; `make check-task` runs after this verdict.
### Observations
- The `calendarDate`-uses-start rule has no observable effect with the committed samples (no range sample has a
  top-level `calendarDate`); mutating it to the end date survives. A test with a samples-path override containing such a
  key would pin it; informational, the claim disclosed it.
- Guard path matching is inconsistent in case: `/HEALTH` is exempt (PathString `==` is case-insensitive) but
  `DELETE /MOCK/scenarios` is 401 (`StartsWithSegments(..., Ordinal)`), while routing itself is case-insensitive.
- The Bearer scheme check is case-sensitive (`authorization: bearer test-token` is 401); RFC 7235 schemes are
  case-insensitive. Harmless for the C# client that sends `Bearer`.
- Building the worktree via the `/tmp` symlink path breaks `.editorconfig` matching (CS1591 errors); building from
  `/private/tmp/...` is clean. Environment only, not the change.
### Not reviewed
- `make check-task` (implementer's next step); concurrency of `MockState` under parallel requests beyond reading the
  lock.

## Round 2 — 79bdfda (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied the Round 1 experiment and mutated the new test's target. First, in the worktree at
79bdfda, I removed the new `Path.GetFullPath` from `Program.cs`. I expected the new test to go red. It did:
`DownloadShouldWorkWithARelativeSamplesPathOverrideAsync` failed (65 passed, 1 failed), and with the fix restored the
suite is 66 passed, 0 failed. Second, I re-ran the Round 1 repro with `dotnet run`,
`--MockGarmin:SamplesPath=../../resources/samples/garmin` and curl. I expected 200. The download is now 200 and
byte-identical to the sample (`cmp`), and `/hrv-service/hrv/2026-12-06` is still 200.
### Findings
none
### Done-when
- FIT download byte-identical, unknown id 404 — met, now also with a relative `MockGarmin:SamplesPath` (test and curl).
- All other items unchanged since Round 1 (met); `make check-task` runs after this verdict.
### Observations
- Round 1 observations stand as the implementer chose not to change them: rewrite-uses-start cannot be observed with
  the samples; guard path and Bearer scheme case handling are uneven. Informational.
### Not reviewed
- `make check-task` (implementer's next step).
