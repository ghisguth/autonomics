# M6.32 — falsifier

## Round 1 — 58bcaa1c (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I neutered both validators in the scratch worktree
(`CalendarOptionsValidator.Validate` and `GarminBaseUrlsValidator.Validate` forced to always return
`ValidateOptionsResult.Success`) and re-ran the three tests. All four rows went red: host start then
failed with `TimeZoneNotFoundException`/`ArgumentException` from `LocalCalendar`, not
`OptionsValidationException`. So the assertions are load-bearing on the validator firing during
`host.StartAsync()`, and a passing validator fails the test rather than silently passing. I decompiled
`Host.StartAsync` (Microsoft.Extensions.Hosting 11.0.0): startup validation runs before any hosted
service, and a single `OptionsValidationException` is rethrown via
`ExceptionDispatchInfo.Capture(validationFailures[0]).Throw()`, so the identity the test asserts is the
host's own. I decompiled `WebApplicationFactory`: `ConfigureHostBuilder` calls `CreateHost` (the
override builds only, no `host.Start()`) and the tests call `host.StartAsync()` directly, bypassing
`CreateClient`/lazy-start; the factory's `Dispose` runs only at the `using`-scope exit, after the
assertion. I checked out BASE `0058a30` and ran the full ComponentTests suite 4x under xUnit parallel
class execution: 527/527 green, no `ObjectDisposedException` signature — the old race did not reproduce
(a rare check-batch-load flake the brief documents).

### Findings
1. None. No blocking finding: the asserted exception is the host's own `OptionsValidationException`,
   rethrown with its identity intact before any hosted service, and no factory-disposal machinery runs
   between the throw and the test's catch, so the B009 failure mode is unreachable by construction.

### Done-when
- Repeated isolated runs of `Autonomics.ComponentTests` green — met: implementer ran
  `dotnet test src/Autonomics.ComponentTests/Autonomics.ComponentTests.csproj` twice (527 total,
  0 failed); I re-ran the three classes twice green (17/17) after restoring my mutations, and a full
  BASE run was 527/527.
- Failure mode shown unreachable by construction — met by this round: red proof (tests go red when
  validators neutered) + decompiled `Host.StartAsync` (validation first, `ExceptionDispatchInfo`
  rethrow, before hosted services) + decompiled `WebApplicationFactory` (override builds unstarted;
  tests bypass `CreateClient`) + structural argument (factory `Dispose` only at `using`-scope exit;
  no concurrency between the throw and the catch; each test owns its factory/host). The report's own
  structural argument is the implementer's close-out deliverable.
- `git diff --stat 0058a30..HEAD` lists only files under `src/Autonomics.ComponentTests/` — met: 4
  files, all test files.
- `make check` then `make check-task` green — not run by me (the falsifier never runs the gate); the
  implementer runs it after this round.

### Observations
- The neutered-validator red proof exposed a second, independent host-start failure source for a bad
  zone: `LocalCalendar`'s constructor throws `TimeZoneNotFoundException`/`ArgumentException` when it is
  resolved. With the validator intact the startup validator's `OptionsValidationException` fires first
  and short-circuits, so the tests still assert `OptionsValidationException`. Informational, not a defect.
- `UnstartedHostFactory.Dispose` re-disposes `_host` after `base.Dispose` already disposed the same
  instance; harmless (idempotent) and matches claim 3 — the green runs show no teardown exception.

### Not reviewed
- The full C# suite and `make check-task` (role forbids the falsifier running the gate).
- The implementer's report structural argument (not yet in the run dir; their close-out deliverable).

## Round 2 — 21b18d00 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I removed both `// passes-at-base:` comment lines from
`src/Autonomics.ComponentTests/CalendarComponentTests.cs` in the scratch worktree and re-ran the gate's own
`cs_at_base` (real BASE worktree at 0058a30, real dotnet build + test there): with the markers present the check
printed `0 new C# tests fail at BASE, 2 waived (passes-at-base)`, 0 FAILs, and both tests passed at BASE (the
waiver is doing real work); with the markers removed the same call returned exactly the 2 FAILs the implementer
reported (`passes at BASE: it does not test the change`). The diff `58bcaa1c..21b18d00` is two added comment lines
and nothing else (`git diff --stat`: 1 file, 2 insertions, no `-` lines). I restored the file and re-ran the two
host-start tests at HEAD: 3/3 green (the Theory's two cases plus the Fact), so the comment-only commit changes no
behaviour and the round-1 determinism conclusions (validator fires first in `Host.StartAsync`,
`OptionsValidationException` identity intact, no factory-disposal race) stand unchanged for 21b18d00.
### Findings
1. None.
### Done-when
- `git diff 58bcaa1c..21b18d00` comment-only — met: only the two `// passes-at-base:` lines added, no code or
  assertion touched.
- Marker format satisfies tools/check.py — met: `cs_waived` returns True for both tests with the markers and
  False without them; the gate's `cs_at_base` reports 2 waived / 0 FAIL with markers and 2 FAIL without.
- Round 1 determinism conclusions hold at 21b18d00 — met: comment-only change; both tests re-run green at HEAD.
### Observations
- The waiver comment is long (single line, well over the usual comment width) but C# comment width is not gated;
  informational only.
### Not reviewed
- `make check-task` as a whole (the falsifier never runs the gate); I ran only the `tests-fail-at-base` C# path,
  which is the check the commit fixes.
