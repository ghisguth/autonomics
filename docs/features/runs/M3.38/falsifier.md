# M3.38 — falsifier

## Round 1 — 034a49bd (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I made the fix's key mechanism a noop — `GatedHostLifetime.WaitForStartAsync` returns
`Task.CompletedTask` instead of awaiting the gate — in my scratch worktree, rebuilt, and ran the pinning test;
I expected it to go red with the captured Base red's inner-exception signature. It went red: "should throw
OptionsValidationException but threw System.ObjectDisposedException" (CalendarComponentTests.cs:132), the exact
signature of run-15's captured red and of the pin at the task's Base 610863f8. I then ran the same mutation over
the whole CalendarComponentTests class (7 cases): only the new pin fails; the four pre-existing M6.32 host-start
cases stay green (they lack the bounded wait that forces the disposal to land). I restored, checked out the task's
Base 610863f8 with only the HEAD test file and ran the pin: red with the same ODE signature (3.0 s). I checked out
the batch base fa5ba479 with only the test file: red; with the fix file added too: green (5.2 s) — the waiver's
stated mechanism, verified both ways. Full ComponentTests at HEAD: 528/528 (30.4 s). `make check` at HEAD: GREEN,
`tests-fail-at-base INFO` "0 new C# tests fail at the batch base fa5ba479, 1 waived (passes-at-base)". The
framework claims check out against the fetched v11.0.1 sources: `HostingAbstractionsHostExtensions.RunAsync`'s
`finally` disposes the host on failure (HAEH.cs:62-79); `Host.StartAsync`'s first await is
`_hostLifetime.WaitForStartAsync` (Host.cs:86); `IHostLifetime` is resolved from the final service provider after
the configure-services actions (HB.cs:325, 346-349), so the gated registration wins.

### Findings
1. None. The fix is right, the pin is a real pin (red without the gate, red at Base, green with it), and the
   waiver is honest.

### Done-when
- Captured red at Base first (loop, cap 10 natural + 5 amplified) — met: repro-1..10 natural all exit 0 at
  `total: 1721 / failed: 0`; repro-11..14 amplified green; repro-15 amplified suite A exit 2, xunit report names
  `HostStartShouldFailWithTheKeyAndTheValueWhenTheZoneIsUnknownOrBlankAsync(zone: "")` "should throw
  OptionsValidationException but threw System.ObjectDisposedException" (CalendarComponentTests.cs:92). Monitor
  peak pg_stat_activity 99/100, up to 4 postgres:17 containers; the red's inner exception is ODE, not Npgsql —
  the Lifecycle branch is taken, as the brief's Fix-design directs.
- Report names the shared resource + Fix-design branch; invariant pinned by a test that fails at Base — met: the
  pin fails at Base 610863f8 (my run, ODE signature) and under the gate-removal mutation; the report is written
  after my GO (pending-by-design per the skill's step order).
- Falsifier experiment in a scratch worktree: mutate the key mechanism, reproduction goes red with the same
  signature — met: this round's experiment (gate hold noop → pin red with ODE, same signature as run-15).
- Ten consecutive green full-suite runs after the fix — pending-by-design: scheduled after this GO (the claim
  states it; the repro loop and `make check-task` run post-GO per the skill).
- SPA: none — met: no SPA file in the diff (`git diff --stat` is two ComponentTests files).
- `make check` then `make check-task` green — `make check` met (GREEN, waiver INFO above); `make check-task`
  pending-by-design (runs after this GO).

### Observations
- The four pre-existing M6.32 host-start cases (CalendarComponentTests theory ×2, missing-zone, Garmin) stay
  green under the gate-removal mutation because they have no bounded wait that forces the entry point's
  failure-time disposal to land before their `StartAsync`. Only the new pin deterministically surfaces the race.
  This is not a defect — the pin is the new deterministic guard the brief asked for — but it means the older
  cases remain load-sensitive on their own; a future reader should not read their green as proof the race is
  gone. Informational only.
- `TestDrivenHost` implements `IHost` but not `IAsyncDisposable`; the framework's `RunAsync` finally prefers
  `DisposeAsync` when present. The app's entry point still disposes the inner host correctly through the
  wrapper's `Dispose()` path because `TestDrivenHost.Dispose()` forwards to `_inner.Dispose()`, and the gate is
  disposed separately in the factory's `Dispose(bool)`. No leak observed (528 green, no hangs). Informational
  only.

### Not reviewed
- The 10-run post-fix proof and `make check-task` (both scheduled after this GO by the skill's step order; not
  mine to run).
- The report file (written after GO; `make end-task` checks it against the PNG list and the falsifier rounds).
