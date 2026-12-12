# M5.9 — falsifier

## Round 1 — 349ddb40 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I added a test (worktree `falsify-M5.9`, `src/shell/Falsify.test.tsx`) that renders `TimeZoneGate`
with status answering `Europe/Berlin`, then makes `/api/status` answer 503 and calls
`client.refetchQueries({ queryKey: queryKeys.status() })`; I expected the children to stay. They vanished: the DOM
was only `API unreachable: HTTP 503`. Reordering the gate (check `!status` first, error only without data) turned it
green with all 130 shell and App tests still green. Mutations: hard-coding Los Angeles in `useDateRange` fails the App
Berlin test; disabling the `isKnownZone` check fails the gate's unknown-zone test.

### Findings
1. `TimeZoneGate` checks `error` before `status`, so a failed status refetch after the zone is known replaces the
   whole app (router, shell, page and any unsaved form state) with `API unreachable`. Real trigger: open Settings more
   than 30 s after load (`staleTime` 30 s), `ServiceInfo` mounts a `statusQuery()` observer and refetches; a blip
   (a pod rollout) fails it twice (`retry` 1) and the app is gone. Nothing refetches status afterwards
   (no interval, no window-focus refetch), so the app stays down until a reload or a reconnect event. Before this
   change the same blip only marked the System status card. The claim does not mention it. Smallest fix:
   `if (!status) return error ? <p>API unreachable: …</p> : <p>Loading…</p>;` and a gate test for "keeps its
   children when a later status refetch fails".
2. (tests) `App.test.tsx` "hides the range control on Settings" became vacuous: it is synchronous and now asserts
   against the gate's `Loading…`. With `{showRange && <RangePicker />}` changed to `{<RangePicker />}` in
   `AppShell.tsx` it passes at HEAD and fails at BASE. Smallest fix: await the
   Settings `h1` with `findByRole` before the `queryByRole` assertion.

### Done-when
- `TIME_ZONE` gone, zone required on `todayIn`, `resolveRange`, `formatInstant` — met (diff; `git grep TIME_ZONE`
  shows only `TEST_TIME_ZONE`).
- `timeZone.ts` with null context and throwing `useTimeZone` — met (diff).
- `TimeZoneGate.tsx` pending, error, unknown zone, provider; `App.tsx` wraps `BrowserRouter` inside
  `QueryClientProvider` — met as written; see Finding 1 for the refetch-error case.
- `useDateRange`, `TrainingSnapshot`, `RangePicker`, `RangeSheet`, `StatusBar` use `useTimeZone`; `StatusBarView`
  has a `timeZone` prop — met (diff).
- Test helpers (`src/test/timeZone.ts`, provider in `renderWithProviders`, literal zone in `clock.ts` with a comment
  naming `shell.ts`) — met (diff).
- New tests fail on Base — met: the App Berlin test fails when `useDateRange` ignores the zone (my mutation);
  claim's base run reports range, time and App Berlin red; `todayIn` Berlin passes at base, as the claim says.
- Existing tests keep LA via `TEST_TIME_ZONE`; App tests moved to `findBy` — met, except Finding 2.
- `git grep -n "Los_Angeles"` outside tests and `src/test/` — met: no output (rc 1).
- `make visual` green, no baseline change — not re-run (expensive); `git diff --stat` shows no PNG.
- `make check`, `make check-task` — check per claim; check-task is the implementer's next step.

### Observations
- The App Berlin test calls `vi.useRealTimers()` at the end of the body; a failing assertion leaks the fake `Date`
  into later tests. Moving it to `afterEach` is safer.
- Only `useDateRange` and `formatInstant` have a non-LA test; the zone wiring in `TrainingSnapshot`, `RangePicker`,
  `RangeSheet` and `StatusBar` is exercised only with the LA zone (the brief did not ask for more).
- Behaviour change (status fetched on every page, gate message on a failing status) is stated in the claim.

### Not reviewed
`make visual` (not re-run); Intl output on other ICU builds for `GMT+1`.

## Round 2 — 481317b4 (re-check of round 1)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I put the round-1 gate (`error` checked first, from 349ddb40) back under the new test "keeps its
children when a later status refetch fails"; I expected it to go red. It stayed green (5 of 5 passed). Adding one
flush after the refetch made it red on the old gate and green on 481317b4:
```
await act(() => new Promise((resolve) => setTimeout(resolve, 0)));
```
I also restored `{<RangePicker />}` (no `showRange`) in `AppShell.tsx`: "hides the range control on Settings" now fails
as it should. At 481317b4 the shell, App, dateRange and format suites pass: 20 files, 262 tests.

### Findings
1. (tests) The new gate test cannot fail. Its assertions run right after `await client.refetchQueries(…)`, before
   React re-renders the gate with the error state, so they still see the old children. The gate fix is correct
   (Finding 1 of round 1 is fixed in the code), but nothing proves it. Smallest fix: add the `act` flush above, after
   the refetch and before the assertions, in `src/shell/TimeZoneGate.test.tsx`.

### Done-when
- Round 1 Finding 1 (gate drops the app on a refetch error) — fixed in `TimeZoneGate.tsx`; its proof is Finding 1.
- Round 1 Finding 2 (vacuous Settings range test) — fixed: the mutation above turns it red.
- Every other item is unchanged since round 1 and still met.

### Observations
`vi.useRealTimers()` now runs in `afterEach`, which resolves the round-1 observation.

### Not reviewed
`make visual` (no SPA layout change since round 1).

## Round 3 — 13caec99 (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I put the round-1 gate (`error` checked first, from 349ddb40) back under the gate tests at 13caec99;
I expected "keeps its children when a later status refetch fails" to go red. It did (1 failed, 4 passed); with the
13caec99 gate all 5 pass.

### Findings
none

### Done-when
- Round 2 Finding 1 (the gate refetch test could not fail) — fixed: the mutation above turns it red.
- Every other item is unchanged since round 2 and still met (13caec99 changes only `TimeZoneGate.test.tsx`).

### Observations
none

### Not reviewed
`make visual` (no SPA layout change since round 1).
