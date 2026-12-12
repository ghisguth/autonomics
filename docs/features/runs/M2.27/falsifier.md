# M2.27 — falsifier

## Round 1 — 64732859 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktree `falsify-M2.27` I changed the morning job's minute in `SyncSchedule.Jobs` from 30 to 45.
I expected the lock to go red. It did: `JobsShouldMatchTheScheduleOfEachCronJobManifest` failed with "change
src/Autonomics/ReadModels/SyncSchedule.cs and the manifest together", and 4 `NextAfter` cases failed. Then I made 9
manifest-side edits, one at a time, each restored before the next. Red: the day schedule 9 -> 10; the morning
`timeZone` -> Berlin; the config-map zone -> Berlin; the `schedule:` line deleted; the `schedule:` line duplicated; an
extra `garmin-sync-night-cronjob.yaml`; the morning file listed twice in skaffold; a prod patch replacing
`rawYaml/6` with `garmin-sync-day-cronjob-prod.yaml`. Survived: a prod patch `op: remove` on `/manifests/rawYaml/6`
(see Observations). My batched sed mutations of `NextAfter` and the controller were refused by the permission
classifier, so I did not run them. The implementer's own undo results cover those hunks.

### Findings
none

### Done-when
- Lock test (schedule, timeZone vs config map, file set, skaffold once, profiles name no cronjob, message text) —
  met: 8 of the 9 manifest edits above go red, and so does 30 -> 45 in `Jobs`.
- `NextAfter` table, gap, repeated time, empty throws — met: all cases are present with the brief's values, and
  the `SyncScheduleTests` + `StatusControllerTests` binary gives 15 passed at HEAD.
- `StatusControllerTests` 14:00Z; `CalendarComponentTests` Berlin 04:30Z — met by reading: the controller
  assertion is present and green. The component test needs Postgres, and I did not run it.
- Wire json, `types.ts`, descriptor in the api commit — met (886be55 diff).
- `StatusBar.test.tsx` (LA, Berlin, ` (due)`, null hidden, running shown, URL routing, call count before/after,
  60 s re-read) — met: `npx vitest run` on the 5 touched files gives 123 passed.
- TS fixtures (App, ServiceInfo, TimeZoneGate, `visual/fixtures/shell.ts` 23:00Z) — met (diff).
- Baselines — met: only `sync-details-desktop-light.png` and `sync-details-mobile-light.png` changed, in their
  own commit 6473285. I compared old and new images: the only change is the added row "Next scheduled run
  2026-11-18 15:00 PST", and the sheet grows by one row.
- Docs API.md and GARMIN.md — met (diff).
- `git diff --stat 577bd0d.. -- deploy src/Autonomics/Sync` — met: no output.
- `make check` / `make check-task` — not run by me (the implementer runs them).

### Observations
- The skaffold half of the lock catches only a profile that names a file containing "cronjob". A prod patch
  `op: remove` (or `replace` with a file without "cronjob" in its name) on a CronJob's `rawYaml` index passes.
  That matches the brief's Done-when wording, but not the Diagnosis claim that the test proves the prod profile
  never swaps a CronJob file. Possible hardening: assert that the profiles' patch paths are exactly
  `/manifests/rawYaml/2` and `/manifests/rawYaml/4`.
- The sheet row sits after Cool-down, at the end of the list. The brief said "after the Next run row"; in the
  rendered order Cool-down comes after Next run, so this still meets the brief literally.
- The 60 s `refetchInterval` on the StatusBar observer also re-polls the status query shared with `TimeZoneGate`
  and `ServiceInfo`. That is safe because the gate keeps its children on a later refetch failure (M5.9 fix,
  `TimeZoneGate.tsx`).

### Not reviewed
I did not run the NextAfter/controller hunk mutations myself: my combined sed command was refused and I did not
retry it piecemeal. I did not run `CalendarComponentTests` (needs Postgres) or `make visual`.

## Round 2 — 64732859 (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** In worktree `falsify-M2.27` I undid each production hunk with one Edit, ran the matching test and
restored that file before the next. Red: `tick > instant` -> `>=` (on-tick case); ambiguous `.Max()` -> `.Min()`
(repeated 01:30); the `IsInvalidTime` filter dropped (02:30 gap); `ticks.Min()` -> `Max()` (8 red); no
`ToUniversalTime` (7 red on the offset); the first day taken in UTC (the 03:40:51Z evening case, with the kind kept
Unspecified); `DayOf`, `ToLocal`, and the ctor `Zone` on UTC (`LocalCalendarTests`, and `StatusControllerTests`
for the ctor); the controller on `TimeZoneInfo.Utc`; a second drifted `GetUtcNow()` read; `[JsonIgnore]` on
`NextScheduledSyncAt` (`WireContractTests`); the StatusBar `refetchInterval` disabled; ` (due)` never appended; the
null guard dropped (both hide tests); the container passing `null`. One survived: `STATUS_REFETCH_MS` set to
`3_600_000` left all 36 `StatusBar.test.tsx` tests green.

### Findings
1. (tests) The 60 s refetch is not pinned: "re-reads the status every 60 s" advances by the imported
   `STATUS_REFETCH_MS`, so any value passes. The Done-when asks that advancing 60 s re-reads the status. Repro:
   set `STATUS_REFETCH_MS = 3_600_000` in `src/api/queries.ts`, then run
   `npx vitest run src/shell/StatusBar.test.tsx`
   (36 passed). Smallest fix: `vi.advanceTimersByTime(60_000)` in that test (or
   `expect(STATUS_REFETCH_MS).toBe(60_000)`).

### Done-when
- `StatusBar.test.tsx` "with fake timers, advancing 60 s re-reads `/autonomics/api/status`" — NOT met: the test
  advances the constant, not 60 s (finding 1).
- All other items — as in round 1. Each production hunk's test now has my own mutation behind it (above).

### Observations
- A plain second `GetUtcNow()` read cannot be observed under the fixed `FakeTimeProvider`, so I mutated with a
  drifted read (`+3 h`), which goes red. The single-read rule itself rests on reading the code.
- Round 1 observations still stand (the skaffold `op: remove` gap, and the row placed after Cool-down).

### Not reviewed
`CalendarComponentTests` (needs Postgres), `make visual`.

## Round 3 — 491e0d18 (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktree `falsify-M2.27` at 491e0d18 I re-applied the round 2 survivor with one Edit,
`STATUS_REFETCH_MS = 3_600_000` in `src/api/queries.ts`; I expected "re-reads the status every 60 s" to go red. It
did: `npx vitest run src/shell/StatusBar.test.tsx` gave 1 failed, 35 passed. After restoring the file: 36 passed.

### Findings
none

### Done-when
- `StatusBar.test.tsx` "advancing 60 s re-reads `/autonomics/api/status`" — met: the test now advances the literal
  `60_000` (491e0d18), and the mutation above turns it red.
- All other items — as in rounds 1 and 2. The only change since 64732859 is that test file
  (`git diff 64732859..HEAD --stat`: 1 file, 2 lines), so no production code changed.

### Observations
Round 1 observations still stand (the skaffold `op: remove` gap, and the row placed after Cool-down).

### Not reviewed
`CalendarComponentTests` (needs Postgres), `make visual`.
