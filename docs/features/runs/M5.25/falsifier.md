# M5.25 — falsifier

## Round 1 — b402bb20 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the throwaway worktree I replaced `SampleVariation.Seed`'s `return hash;` with `return 42;`
(FNV loop kept so the constants stay referenced, per the implementer's note on CA1823/IDE0051); I expected the
brief's red — all three vary tests went red (DailyValuesShouldVaryByDateAsync,
SleepAndReadinessShouldVaryWithinRangeAsync, SyntheticActivitiesShouldSpanTheWindowAsync via its distinct-distances
assertion), FlagOff stayed green (104/107).
I then overwrote `SampleStore.cs` and `Program.cs` in the same worktree with their Base (5f2894a) copies and re-ran:
exactly the three vary tests failed and FlagOff passed, reproducing the claimed red-at-Base messages.
Both mutations restored; `git status --porcelain` empty.
### Findings
1. none
### Done-when
- hrv varies by date within 59..75, same date byte-identical — met: `DailyValuesShouldVaryByDateAsync` green at HEAD
  (suite 107/107); formulas independently reproduced (2026-12-01 -> 61, 2026-12-02 -> 74).
- sleep 53±10 clamped, readiness 10..80, a red day <= 25 in the window — met:
  `SleepAndReadinessShouldVaryWithinRangeAsync` green; independent FNV-1a check: 24 red days in 2026-10-08..2026-12-06,
  first 2026-10-08 score 18; 40 staggered 60-day windows across 2026-2030 all contain a red day.
- >= 6 synthetic activities alternating running/strength across the 60 days, newest first, each downloads its template
  zip — met: `SyntheticActivitiesShouldSpanTheWindowAsync` green (8 synthetic, alternation by id parity, download
  bytes == template zip).
- flag off default, suites green — met: `dotnet test tools/Autonomics.MockGarmin.Tests` total 107 / failed 0;
  `dotnet test src/Autonomics.Garmin.Tests` total 261 / failed 0; FlagOff guard green.
- red-at-Base test — met: Base `SampleStore.cs` + `Program.cs` in the falsify worktree -> the three vary tests fail,
  FlagOff passes (104/107), matching the claimed messages.
- falsifier experiment (constant seed) — met: `return 42;` -> DailyValues and SyntheticActivities (and
  SleepAndReadiness) red; restored, worktree clean.
- no SPA changes — met: `git diff <BASE>..<HEAD> --stat` shows no file under `src/Autonomics/ClientApp/`, no PNGs.
- `make check` then `make check-task` green — `make check` claimed green at HEAD and the falsify-worktree builds are
  analyzer-clean (0 warnings, 0 errors); `make check-task` is the expensive gate the implementer runs after this GO
  and was not re-run here. Stamp prerequisites verified: this round names HEAD (b402bb20) and check.py parses.
### Observations
- `DateFormat` const duplicated (private) in `SampleVariation.cs` and `SampleStore.cs`; cosmetic only.
- With the flag on the nested `calendarDate` strings inside the three samples still read the committed 2026-12-06;
  the implementer reported this under Found, the brief varies only numeric fields, and `DailyWellnessProjector` takes
  `Date` from the request date, so nothing consumes the stale string. Informational, as claimed.
- Synthetic `startTimeLocal` uses a fixed UTC-8 offset, matching the committed templates' convention (verified
  against 90000000010_meta.json); harmless mock data.
- Amendment points all present: `Vary` takes a `JsonNode` and dispatches array (training_readiness) vs object
  (hrv, sleep); seed is `uint` FNV-1a with unsigned modulo everywhere (`% 17u`, `% 9u`, `% 21u`, `% 8u`, `% 16u`,
  `% 3600u`); FlagOff test carries its `// passes-at-base:` line; `MockEndpoints.cs` untouched (ReadJson already
  receives the date); compose/manifest env added and `test_compose.py` (39 OK) + `test_manifests.py` (125 OK) pass.
### Not reviewed
- `make check-task` (expensive gate, runs after GO); live curl reproduction (the in-process HTTP tests exercise the
  same code path); the implementer's U2-U7 individual undo experiments (covered in aggregate by the constant-seed
  and red-at-Base runs above).