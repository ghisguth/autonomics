# M6.22 — falsifier

## Round 1 — 34b703e5 (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I mutated the four changed hunks in `/tmp/autonomics/Autonomics/worktrees/falsify-M6.22` (trailing-mean
window `window` → `window - 1`; restored `BodyPage`'s `MAX_RANGE_DAYS` fallback; dropped the `'` from the January label;
dropped the own-day exclusion in `otherDayValues`), and I expected the tests the brief names to go red; all did:
"draws the steps 7-day mean over a multi-year range" plus "starts the steps window 6 days back", "asks the last-reading
endpoint when the range is empty, not the whole archive" plus 5 more empty-range tests, "shows the year on a January
tick of a multi-year range", "keeps the dot of a lone connected reading" — 10 failed / 122 passed. After `git restore`
the same 8 touched test files are 265/265 green. A fifth mutation (dropping the `multiYear &&` gate) stayed 13/13
green: no unit test pins the "plain `Jan` otherwise" slice (Observation 1).

### Findings
1. none — every Done-when item has a test or command that shows it (below), and both brief experiments go red.

### Done-when
- WellnessView O(N) pre-pass keyed by source/divisor/window, identical mean — met: the `meanOf` cache is created inside
  `chartPoints` and keyed `source|divisor|window`; `trailingMeans` is one pass over the sorted days with the same window
  `addDays(date, 1 - window)`..`date`, `MIN_MEAN_READINGS = 4`, nulls skipped; the three existing mean tests stay green
  (`npx vitest run src/wellness/WellnessView.test.tsx` → 35/35 at HEAD); the window-shift mutation turns the
  multi-year test red.
- `GET /api/body/last?kind=scale|tape` → `{"kind":…,"date":…}`, null date when the kind has none, 400 for
  missing/unknown kind, 503 without a DB — met:
  `dotnet test src/Autonomics.ComponentTests/Autonomics.ComponentTests.csproj -- --filter-method "*GetBodyLast*"`
  → 6/6; `*WithoutADatabaseShouldAnswer503*` → 57/57 (includes `api/body/last` with no query); kind is compared
  ordinally (`kind != scale && kind != tape`) so `Scale` → 400 `errors.kind`; the store query is
  `Where(Kind == text).OrderByDescending(MeasuredLocal).Select(Date).FirstOrDefaultAsync`, the
  `(kind, measured_local, seq)` index.
- `BodyPage.tsx` no longer contains `MAX_RANGE_DAYS`, the notice uses `bodyLastQuery(family.kind)`, text/Show-it/upload
  unchanged — met: `grep -c MAX_RANGE_DAYS src/Autonomics/ClientApp/src/body/BodyPage.tsx` → 0; the diff moves only the
  source of `last` (`EmptyNotice` text and range arithmetic untouched, `known` prop survives); restoring the fallback
  turns the six empty-range tests red.
- `TimeSeriesChart` draws the same dots with no `rows.some` per point — met:
  `grep -c 'rows.some' src/Autonomics/ClientApp/src/components/charts/TimeSeriesChart.tsx` → 0;
  `otherDayValues` is computed once per non-bar series per chart and indexed by `seriesDot`; the own-day-exclusion
  mutation turns "keeps the dot of a lone connected reading" red.
- Six lazy routes behind one Suspense whose fallback is a `text-muted text-sm` "Loading…" paragraph, recharts in its own
  chunk, no single chunk carries every page — met: `npm run build` in the worktree → 11 JS chunks, one per page plus
  `recharts` 504,767 B, `index` 458,015 B, `SettingsPage` 30,370 B, `WellnessPage` 14,628 B, `TimeSeriesChart` 11,906 B,
  `RunsPage` 11,895 B, `BodyPage` 10,917 B, `StrengthPage` 8,073 B, `SummaryPage` 6,675 B, `FamilyTabs` 3,271 B,
  `Value` 220 B — byte-for-byte the claim's sizes; `DashboardPage` stays eager.
- `monthTicks` labels a January tick `Jan 'yy` when first and last day differ in year, plain `Jan` otherwise — met: the
  year-tick test is green at HEAD and red under the label mutation; the "otherwise" half is unpinned by any test
  (Observation 1), the code implements it.
- Tests that fail at Base and pass after — met: the claim's red-first run at f5baedd (9 vitest failures incl. the six
  BodyPage empty-range ones, 6×404 for `*GetBodyLast*`); my mutations show each new test exercises its change; the C#
  404-at-Base is structural (the route is new in `afdfe38`).
- Falsifier experiments (scratch worktree only) — met: both ran in `/tmp/autonomics/Autonomics/worktrees/falsify-M6.22`,
  both red as above, worktree restored (`git status --porcelain` empty), never in the main checkout.
- Measure before and after on a 3-year range, for the report — met via the claim, not independently re-runnable (the
  scratch bench files are deleted; the item says "not a gate"): wellness render 1193.9/1186.2/1200.6 ms at Base vs
  1046.9/1076.3/1050.8 ms after; bundle 1,060,017 B in one chunk vs the 11 chunks above; body fallback 233,350 B →
  36 B. `R/` is empty now (expected: the report is written before `make end-task`); the report must carry these numbers
  from the runs it names.
- `make visual` green — met: re-ran at HEAD → exit 0, 76 passed / 20 skipped, every baseline byte-identical;
  `git diff --stat f5baedd..HEAD` contains no PNG, so no baseline accept is mixed into a code commit.
- `make check` then `make check-task` green — `make check`: GREEN per the claim (log `/tmp/check-m622-final.log`); I did
  not re-run it or `make check-task` (the implementer's gates, not mine). What I re-ran independently: 265/265 vitest on
  the 8 touched files, the five C# filters above, `npm run typecheck` exit 0.

### Observations
1. The "plain `Jan` otherwise" half of the monthTicks item has no test: dropping the `multiYear &&` gate leaves
  `ThrottleStripView.test.tsx` 13/13 green (ran it) because the only single-year fixture with a January tick ("keeps a
  year of month labels from crowding a phone…", `rangeDays("2025-12-15", 365)`) asserts tick count and `max-sm:hidden`
  classes, not label text. The code is right and the item's change is proven red-first; a one-line `// passes-at-base:`
  label assertion would close the slice.
2. `otherDayValues` runs for every non-bar series even when `connect !== true` and `joinedDays` is then unused — a small
  extra O(N) per render for non-connected series where the old code only scanned for `connect === true`. The net win
  stands (every Body series is `connect: true`); no action.
3. `trailingMeans`' two-pointer window assumes `days` is oldest-first (the old per-day `filter` did not). True at every
  source I checked: `WellnessStore.GetDaysAsync` does `.OrderBy(e => e.Date)` and the fixtures/tests build in order;
  the function comment states the assumption.

### Not reviewed
- The claim's red-first runs at Base f5baedd (9 vitest failures, 6×404): not re-run — a Base checkout in a second
  worktree is a cold full build; the 404s are structural and the vitest reds are the same tests my mutations turn red.
- The two measurement benches (wellness render, body fallback query): scratch files deleted per the claim, not
  re-runnable within the round cap; the item is explicitly "not a gate".
