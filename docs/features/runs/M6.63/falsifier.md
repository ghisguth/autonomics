# M6.63 — falsifier

## Round 1 — 2a8c4e05 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**TASK (M6.63):** GO
**TASK (M6.64):** NO-GO — the session→record carry of `RequestsSent` in `GarminConnectSession.OpenAsync` (both failure
sites) is unpinned: dropping it from both sites leaves GarminConnectClientTests 82/82 and SyncComponentTests 86/86
green (E6), so an open-failure row would silently report 0 again — the defect class M6.64 targets. Class `tests`.
**TASK (M6.65):** GO
**TASK (M6.66):** GO

**Experiment:** I neutered each fix's key line and the branch the new tests pin: dropping the `Failures` add in the
refresh-stop branch, moving `RequestsSent++` out of the retry loop, an off-by-one on `day >= resumedFrom`, reverting
the open-failure branch to the Step-based count, and shortening the delay test's client delay to 100 ms each turned
exactly one brief-named test red; dropping the `RequestsSent` carry from both `OpenAsync` failure sites — the leg the
ratified scope note calls essential — turned nothing red.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `_state.Failures.Add(refresh)` in SyncRunner.FailCall's refresh-stop branch; ran RefreshStopMidRunShouldBeListedInTheFailedStepsAsync | Done-when M6.63-1; fix: SyncRunner.cs:148 | caught: red, `DeepEquals` false (failed_steps lacked the refresh element), RC=2 |
| E2 | Moved `RequestsSent++` from inside the retry loop to before it in GarminConnectSession.ExecuteAsync; ran ARequestResentAfterTheForcedRefreshShouldCountEachSendAsync | Done-when M6.64-1; fix: GarminConnectSession.cs:303 | caught: red, `RequestsSent` 2 ≠ 3, RC=2 |
| E3 | `day >= resumedFrom.AddDays(1)` in SyncService.ResumeFrom; ran TheResumeDayItselfFailingAgainShouldBeGivenUpAsync | Done-when M6.65-4; fix: SyncService.cs:126 | caught: red — second run held the day (resume_from 2026-11-25, expected NULL), RC=2 |
| E4 | Delay test's client request delay 1 s → 100 ms; ran StatsAndBodyShouldWaitTheRequestDelayBeforeTheDateRangeAsync | Done-when M6.66-1/-4; fix: GarminConnectClientTests.cs:560 | caught: red, steps = 100 ≤ 999; the count==3 wait still fired, RC=2 |
| E5 | Reverted the open-failure branch to `failed.Step is null ? 0 : 1`; ran OpenFailedAfterARefreshShouldReportTheRequestsTheSessionSentAsync | Done-when M6.64-2; fix: SyncService.cs:393 | caught: red (1 failed), the new component test pins the branch |
| E6 | Dropped `, RequestsSent` from both GarminConnectSession.OpenAsync failure sites (:60, :74); ran all GarminConnectClientTests + all SyncComponentTests | bug class: open-failure rows under-report requests; fix: GarminConnectSession.cs:60,74 | escaped: 82/82 + 86/86 green — the carry is unpinned |

### Findings
1. M6.64: no test pins the session carrying `RequestsSent` into the `GarminConnectFailed` record
   (`GarminConnectSession.cs:60`, `:74`) — the leg the ratified scope note calls essential ("or production open-failure
   rows would always report 0"). E6: both failure sites neutered, both suites green.
   `dotnet test src/Autonomics.Garmin.Tests --filter-class '*GarminConnectClientTests'` +
   `dotnet test src/Autonomics.ComponentTests --filter-class '*SyncComponentTests'` at the mutation.
   Smallest fix: `failed.RequestsSent.ShouldBe(1);` in
   AnUnauthorizedSocialProfileWhoseRefreshIsUnavailableShouldCarryTheAnswerAsync (401 then refused refresh: one
   request sent, site :60), and the same one-line pin in ASocialProfileWithoutADisplayNameShouldFailTheOpenAsync
   (Unexpected site :74, one request).

### Outside the change
none

### Done-when
- M6.63 refresh-stop branch adds its `SyncFailure` to `Failures`, Stop unchanged, no duplicate when KindOf is null —
  met: read SyncRunner.cs:141-158 (else branch still points at `Failures[^1]`); pinned by
  RefreshStopMidRunShouldBeListedInTheFailedStepsAsync (green at HEAD; E1 red).
- M6.63 one day-format helper serves the three copies — met: grep `yyyy-MM-dd` in src/Autonomics/Sync → only
  SyncDayFormat.cs (code), SyncFailure.cs:15 (doc text), SyncRunner.cs:25 (`StartFormat`, a different shape);
  SyncService's private Format deleted, its call sites switched to `SyncDayFormat.Format`.
- M6.63 suites green — met: SyncComponentTests 86/86, SyncNowComponentTests 8/8, Autonomics.Tests `*Sync*` 68/68
  (my runs, RC=0). make check: claim GREEN, not re-run here (see Not reviewed).
- M6.63 falsifier experiment — met: E1.
- M6.64 pin: 401→refresh→200 asserts `RequestsSent == 3 == stub.Requests.Count`, red when the increment leaves the
  loop — met: E2 caught (2 ≠ 3); test marked passes-at-base, which holds (the increment is inside the loop at BASE).
- M6.64 record carries `RequestsSent`, branch sets the actual count, test pins 2 — NOT met end-to-end: field ✓,
  branch ✓ (E5 caught), component test pins 2 ✓, but the session→record carry is unpinned (E6 escaped): the
  observable "the open-failure row reports the true request count" is not proven.
- M6.64 suites green — met: GarminConnectClientTests 82/82 ×20 consecutive (3 + 17 runs, RC=0 each),
  SyncComponentTests 86/86.
- M6.64 falsifier experiment — met: E2.
- M6.65 finish doc states the current rule — met: SyncRunFinish.cs's `ResumeFrom` doc matches the code (a day with no
  successful daily call, or a retry day at or before `window_to - 6` not already resumed; one retry then given up;
  partial only).
- M6.65 `<c>` not backticks; grep finds none — met: grep `///.*`` ` in src/Autonomics/Sync → 0 lines.
- M6.65 one helper, computed once, double write gone, behaviour unchanged — met: `SyncWindowBounds.LeftOut` used at
  SyncService.cs:122-123, both before the loop; grep `AddDays(1 - SyncWindow.MinDays)` in SyncService.cs → 0;
  existing window tests (RetriedDay, ProjectedEndpoint) green inside the 86; HEAD's expressions are value-identical
  to BASE's inline ones (read both).
- M6.65 resumedFrom test passes at Base, green at HEAD, marked additive — met: green at HEAD (86/86), marked
  passes-at-base in the test; BASE pass by code equivalence (BASE's inline `lastSuccess.WindowTo.AddDays(1 - MinDays)`
  is the same value); E3 red proves the branch is exercised.
- M6.65 suites green — met: SyncComponentTests 86/86, Autonomics.Tests `*Sync*` 68/68.
- M6.65 falsifier experiment — met: E3.
- M6.66 delay test waits for count==3 with a timeout, then asserts ordering; no fixed `Task.Delay` — met: 50 ms poll
  ×200 cap; the 1 ms fake-clock steps are the release mechanism, not a fixed sleep; no existing wait helper in the
  test projects (grep); E4 shows the ordering assertion is sensitive to the delay.
- M6.66 rename matches the fixture — met: rows are NoData×2 (204 "", 200 null), ServerError, PrivacyProtected (a
  `GarminFetchFailure` kind, i.e. Failed); assertions check the kind and the absent dateRange.
- M6.66 twenty consecutive green runs — met: 20/20 green on my machine (3 + 17 runs, RC=0); the claim's loaded-machine
  20/20 is the implementer's record (the report is written at end-task).
- M6.66 falsifier experiment — met: E4.
- Scope — met: 2a8c4e0 touches only GarminConnectClientTests.cs; all four commits' files match the briefs' Touch lists
  plus the ratified expansions (SyncDayFormat.cs, SyncWindowBounds.cs, GarminConnectSession.cs, Garmin.Tests path).
  No PNGs in the diff; no analyzer suppressions, no check.toml/check.py edits, no external hosts.

### Observations
- The claim says SyncService's "3 call sites switched"; the diff shows 4 `Format(` replacements (earliest, frontier,
  window.From, window.To). Prose only; the consolidation is complete.
- E5's first application lost indentation and failed the build (SA1137); the re-applied mutation is what went red.

### Not reviewed
- `make check` / `make check-task` (the implementer's gates after this round; all spot suites above are green).
- The 20-run record lives in the implementer's report, written after this round; my 20 green runs stand on their own.

## Round 2 — 678da0d3 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**TASK (M6.63):** GO — unchanged by the fix commit: the diff touches only GarminConnectClientTests.cs and the
registry `rejections` line
**TASK (M6.64):** GO — E6 re-applied at HEAD: both OpenAsync failure sites neutered → exactly the two new pins go
red (9 theory cases, `RequestsSent should be 1 but was 0`); the carry is now pinned end-to-end
**TASK (M6.65):** GO — unchanged by the fix commit
**TASK (M6.66):** GO — unchanged by the fix commit

**Experiment:** I re-applied E6 at 678da0d3 — dropped `, RequestsSent` from both `GarminConnectSession.OpenAsync`
failure sites (:60 exchange-failure, :74 Unexpected) — and ran all GarminConnectClientTests; I expected the
round-1 escape to turn red on exactly the two new pins. 9 cases failed: all 6 of
ASocialProfileWithoutADisplayNameShouldFailTheOpenAsync and all 3 of
AnUnauthorizedSocialProfileWhoseRefreshIsUnavailableShouldCarryTheAnswerAsync, each
`failed.RequestsSent should be 1 but was 0`; the remaining 73 stayed green, so the pins are the only sensitivity to
the carry and nothing else regressed. Unmutated HEAD: 82/82 green (my run, RC=0). Per-site causality holds by
construction: each test's path reaches exactly one of the two return statements.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E7 | Re-applied E6: dropped `, RequestsSent` from both OpenAsync failure sites (GarminConnectSession.cs:60,74) at 678da0d3; ran all GarminConnectClientTests | bug class: open-failure rows under-report requests; fix: GarminConnectClientTests.cs:182,872 | caught: 9 red — every case of the two pinned tests, `RequestsSent should be 1 but was 0`; 73 green; round-1 escape closed |

### Findings
none

### Outside the change
none

### Done-when
- M6.64 record carries `RequestsSent`, branch sets the actual count, test pins 2 — met end-to-end now (round 1 NOT met
  on the session→record carry): E7 shows the carry is pinned at both failure sites; the field and the SyncService
  branch were already pinned in round 1 (E5).
- M6.64 suites green — met: GarminConnectClientTests 82/82 at 678da0d3 (my run, RC=0, warm build).
- M6.63 / M6.65 / M6.66 — not re-run: 2a8c4e05..678da0d3 touches none of their files; their round-1 GOs stand.

### Observations
- The fix commit also adds `rejections: {tests: 1}` to docs/features/registry.yaml under M6.64 — process metadata for
  the round-1 rejection; expected, not a code change.

### Not reviewed
- `make check` / `make check-task` (the implementer's gates after this round; the claim reports both GREEN).
