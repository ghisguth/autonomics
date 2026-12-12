# M5.17 — falsifier

## Round 1 — 1e430d04 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I did two Edits in my worktree, restoring between them. (1) In `ReauthBanner.tsx` I changed
`auth.updatedAt === null` to `=== "never"`, which disables the never-connected branch; I expected the new case to
fail; it failed at line 47 with getByText not found (1 failed, 16 passed). (2) I inverted the check to
`!== "x"`, which sends every expired state to the connect text; I expected the updatedAt-set case to fail; "asks to
log in when the session expired" and "reads the state from the auth route…" failed (2 failed, 15 passed). After the
restore, all 17 passed.
### Findings
none
### Done-when
- New vitest cases fail at BASE and pass after — met. The new case fails without the branch (mutation 1). The
  updatedAt-set case is the existing test "asks to log in when the session expired": `authStatus` in
  `testFixtures.ts` defaults `updatedAt` to "2026-12-10T07:00:00Z", and mutation 2 shows that it guards today's text
  and button. It cannot fail at BASE because BASE already behaves that way, which is the intended reading.
- The report names the C# line — the claim names `GarminSessionService.cs` line 381 (`UpdatedAt = _time.GetUtcNow()`
  in the single `WriteAsync`, which every transition goes through) and line 100 (`row?.UpdatedAt`).
  `GarminAuthStore.WriteAsync` line 50 copies it. The migration seeds `updated_at` as null. I checked all of these.
  The report itself is not committed yet, so `make end-task` verifies it.
- `make check` GREEN — I did not re-run it (the implementer's claim). The vitest file passes 17/17 in my worktree.
### Observations
The diff stat shows two files, both within the Scope. No other SPA file shows "session expired".
### Not reviewed
`make check` (taken from the claim).

## Round 2 — 415000ab (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I checked out 415000ab in my worktree and changed the `App.test.tsx` fixture back to `updatedAt: null`
with one Edit. I expected the re-auth banner test to go red; it failed with "Unable to find … Garmin session expired.
Log in to resume syncing." (1 failed). I restored the file, and the full vitest run passed (72 files, 948 tests).
### Findings
none
### Done-when
- Vitest cases — still met. The fix commit changes only the App fixture to a stored expired session, and
  `ReauthBanner.tsx` is unchanged since round 1. My round 1 mutations still apply.
- C# line in the report, and `make check` GREEN — unchanged from round 1 (`make check` is the implementer's claim).
### Observations
`App.test.tsx` is outside the brief's Touch line; the coordinator allowed it. Other fixtures with status expired:
`visual/fixtures/shell.ts` `garminAuthExpired` has `updatedAt` set, so the garmin-expired visual baselines keep the old
text. `client.test.ts` line 260 uses `updatedAt: null` only to parse the status and renders no banner.
`SyncNowButton.test.tsx` uses the `authStatus` default date.
### Not reviewed
`make visual` (no baseline changed; the expired visual fixture has `updatedAt` set).
