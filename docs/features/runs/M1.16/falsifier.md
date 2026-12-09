# M1.16 — falsifier

## Round 1 — 6211de2 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I changed the matrix cell lookup in my worktree's `StrengthRoutineView.tsx` to match by session date
instead of `activityId` (the brief's known trap). I expected the two same-day columns to show the same cell and the
tests to go red. They did: 2 tests failed (Goblet Squat showed `42.5` in both `10-12` columns, and Overhead Press got
two outlier badges). Second mutation: I dropped `durationS !== movingS` from the Duration title condition, so the
`Timer …` title appears even when the two times are equal. `npx vitest run src/strength` stayed green (16 passed).
That branch has no test (see Observations).
### Findings
none blocking.
### Done-when
- `fetchStrength` + test: met. `client.test.ts` asserts `/autonomics/api/strength?from=2026-08-14&to=2026-11-18`.
- Formatters: met. `formatKg`, `formatSignedKg` (no negative zero), `formatMonthDay` is `slice(5)` on the string,
  `formatDurationHm` reused. `formatGrouped` is new, and nothing else in `format/` duplicates it.
- `StrengthOverviewView`: met. It has the grid classes, the sessions + span, `/wk`, the tonnage in kg, the routine
  counts, the empty state, and `—` with `title="No weighted sets"`. All are asserted in `StrengthOverviewView.test.tsx`.
- `StrengthRoutineView`: met. Heading, session table (nulls show `No data`, the Timer title, zebra only above 10),
  matrix columns keyed by `activityId` with `#1`/`#2`, BW / `—` / weight with a volume title, outlier icon + sr-only
  text + title, delta tones (the rounded value decides the tone), null delta title, empty matrix.
- Tests: met. The fixtures are invented. The outlier test trusts the API flag (31 between 30 and 27 is flagged). The
  remaining required cases (BW vs `—`, same-date columns, the four delta tones, zebra threshold, empty range) all
  have tests.
- `StrengthPage`: met. It uses `useDateRange`, the key `["strength", from, to]`, a loading state, and a
  `role="alert"` 503 message. Its test asserts the exact requested URL and the routine headings.
- Bar: `npx vitest run` gave 265 passed. `npm run lint` is clean and `tsc -b` is clean. `npm run build` (in my
  worktree) built. Hex/`dark:` grep on the changed ts/tsx is empty. The only `new Date(` hits are in pre-existing
  lines of `format/time.ts` and its test, not in added lines. I did not repeat the both-themes check (the claim says
  it was done under vite dev with a mock API rather than `make dev-server`). `make check-task` is still to run.
### Observations
- No test covers the "timer only when it differs" branch of Duration (my second mutation survived). Adding one row
  with `movingS === durationS` and asserting there is no `Timer` title would close it.
- `DeltaCell` shows the null-delta dash when `deltaKg` is set but `firstThirdKg` or `lastThirdKg` is null. The wire
  contract sets all three together, so this is harmless.
- The sticky `thead` sits inside `overflow-x-auto`, so it only sticks inside that container, not the page. This is the
  layout the brief asked for. The claim says nobody looked at it at mobile width.
### Not reviewed
How it looks at mobile width, and whether the sticky header and column work during horizontal scroll. jsdom cannot
show either.
