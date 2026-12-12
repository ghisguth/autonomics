# M5.15 — falsifier

## Round 1 — a321b3d8 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M5.15` I made three Edits to `TimeZoneGate.tsx`, one at a time, restoring the file
after each, and ran `npx vitest run src/shell/TimeZoneGate.test.tsx` each time. (1) I set `refetchInterval` to `false`
while no data: I expected the auto-refetch case to go red, and it did (1 failed, 6 passed, 'zone Europe/Berlin' not
found). (2) I changed the Retry `onClick` to a no-op: I expected the Retry case to go red, and it did. That case uses
`findByText` with its 1 s timeout, shorter than the 5 s interval, so the interval cannot pass it by accident. (3) I made
the interval unconditional (`ZONE_RETRY_MS` also once data exists): I expected nothing to catch it, and nothing did
(7 passed). See Observations. At HEAD, without changes: 7 passed.
### Findings
none
### Done-when
- A failing first load refetches on its own (fake timers) and renders the app — met: the new case goes red under
  mutation (1) and passes at HEAD.
- Retry refetches at once — met: the new case goes red under mutation (2) and passes at HEAD.
- A failure after a zone is known keeps the app — met: the existing case 'keeps its children when a later status
  refetch fails' passes at HEAD and still asserts the app stays on screen.
- `make check` GREEN — met: I ran `make check` in the lane and got `check: GREEN`.
- Scope — met: `git diff 1904df77..HEAD --stat` touches only `TimeZoneGate.tsx` and `TimeZoneGate.test.tsx`;
  `api/queries.ts` is unchanged (the interval is set on the gate's own observer). No PNGs were added or changed.
### Observations
No test pins the brief's "once a zone is known nothing changes" for polling. Mutation (3) polls `/api/status` every
5 s forever, and the suite stays green. The code is correct (`query.state.data ? false : …`), so this is a gap in the
tests only. One possible test: after a successful load, advance fake timers by more than 5 s and assert that `fetch`
was not called again.
### Not reviewed
I did not run `make visual`; the gate runs it. The new button may change the error-state layout if a baseline covers it.
