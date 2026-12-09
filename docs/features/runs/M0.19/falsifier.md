# M0.19 — falsifier

## Round 1 — 5bd350b (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M0.19):** GO
**TASK (M0.20):** GO
**TASK (M0.21):** GO
**Experiment:** In the worktree at 5bd350b I made three mutations and ran each target test. (1) M0.20: the controller
echoes a value (`detail: detail + " abc"` in `FitIndexController.InvalidFile`). I expected the upload test to go red
even though the trace id is stripped. It did: 10/10 InlineData cases failed on `described should not contain`. With the
mutation reverted: 10/10 green. (2) M0.21: `changeTone` reverted to the raw `change`. I expected the new cases to fail.
`npx vitest run src/summary` gave 2 failed / 17 passed (0.04 and -0.04 got text-good / text-bad). (3) M0.19:
`builder.Logging.ClearProviders()` removed from `SeedRun`. I expected the "Seeder failed / Connection refused" log to
come back with no assertion changing. Seeder.ComponentTests stayed 34/34 green and the log had 2 matching lines
(`Seeder failed.`, `SocketException (61): Connection refused`). At HEAD the same run is 34/34 green with 0 matching
lines. So the logger output is pure noise and no assertion depended on it.
### Findings
none blocking.
### Done-when
- M0.19 diagnosis: the report must name the assembly, the test, the cause and the Base count. The claim names
  BodyMeasurementsComponentTests.UploadShouldRejectAnInvalidFileAsync (the "abc" trace-id flake) as the failure, with
1/16   failing at Base. It names the Connection refused line as the expected log of
  SyncComponentTests.SyncShouldFailWithAConnectionErrorWhenThereIsNoDatabaseAsync (`Host=localhost;Port=1`,
  SyncComponentTests.cs:229). This matches M0.17's report ("RED on a Seeder/BodyMeasurements component test"). My
  mutation (3) confirms the log comes from that path on green runs. Met, once the report quotes the docker events and
  the failing log line as claimed.
- M0.19 fix aimed at the cause: met. The real failure is fixed by M0.20 in this group. ClearProviders removes the
  misleading noise and is not a retry or a timeout. `SeedRun.Output` comes only from the injected RichConsole's
  StringWriter, and the logger never wrote there. `SeederHostBuilderFactory` is used only by `SeedRun` in the tests.
- M0.19 same loop at HEAD with 0 failures: met for the named class (0 Postgres or Seeder failures in 16 runs). The loop
  still had 1 failure, an unrelated Garmin.Tests FitScalarExtractor flake. The brief forbids production changes here,
  so that flake has to go to the registry as its own row and must not be left buried in the report.
- M0.19 docs, lock table: n/a, because no lock was added and `make test` is unchanged.
- M0.20 red proof: met as claimed (old assertion plus the deterministic traceparent fails 10/10). It cannot pass
  vacuously: `traceId` is asserted present before it is removed, and mutation (1) shows an echoed value still fails.
- M0.20 intent kept: met. The check stays on the whole body minus the top-level traceId, so it is stronger than
  title/detail alone, and every InlineData case still asserts both "Test Person" and "abc".
- M0.20 20x loop: claimed 20/20 green. I ran 1x green here and did not re-run the loop.
- M0.21 red first, then the 0.05/-0.05 cases: met (mutation (2) gives 2 red; HEAD gives 19 green). Rule parity:
  `changeTone` uses the same `Number(formatDecimal(change))` as `formatSigned` with the same default digits.
  -0.04 becomes -0, which is neither > 0 nor < 0, so the tone is muted. A null change never reaches `changeTone`
  (`vo2.change !== null` guard).
- make check / make check-task: the implementer's step after this verdict.
### Observations
- M0.19's fix file (`tools/Autonomics.Seeder.ComponentTests/SeedRun.cs`) is outside the brief's Touch list. That list
  was written per suspect, and this file is a test helper, not a test body. The deviation is justified by the
  evidence, so the report should say so.
- SyncShouldFailWithAConnectionErrorWhenThereIsNoDatabaseAsync asserts only exit code 1, not that the RichConsole says
  "Connection refused". Now that the log is silent, nothing visible pins the reason. This is pre-existing and out of
  scope.
- The new Garmin flake (`DecouplingShouldUsePlainSpeedWhenThereIsNoEnhancedSpeed`, 92.72 vs 20.00, only under
  concurrent load) may be shared static state in the FIT decode path. That makes it a candidate production defect, not
  just a test problem.
- Falsifier mechanics: in a worktree under `/tmp` the build ignores `.editorconfig` (SA1633/CS1591 errors) unless it is
  run from the `/private/tmp/...` real path.
### Not reviewed
I did not re-run M0.19's concurrent 16-run loops or M0.20's 20x loop (time and Docker load). I did not inspect the
docker events capture, which is not in the run dir.
