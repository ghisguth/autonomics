# M1.12 — falsifier

## Round 1 — de0dcee (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In a detached worktree at de0dcee I applied 17 mutations of my own, one at a time, and ran the whole
vitest suite after each. Caught (red): `from > to` accepted (range.test), calendar validation dropped (range.test x2),
3660-day cap dropped (range.test), failed-run error left out of the title (StatusBar.test), age counted from
`startedAt` (StatusBar.test x3), ApiError `errors` dropped (client.test), ApiError message title before detail
(FitIndexUpload.test), local file name shown (FitIndexUpload.test x2), To-before-From clamp removed
(RangePicker.test), range control shown on Settings (App.test), retries on in renderWithProviders (StatusBar.test),
instant formatted in UTC (time.test, StatusBar.test: 6 red), a mapped `@theme` token with no `:root` entry
(tokens.test), the `@theme inline` block missing (tokens.test suite fails). Survived: `end` removed from the Dashboard
NavLink (an equivalent mutant: react-router v7 never marks `to="/"` active on `/runs`), the file input not reset
after a pick, and the preset change made with `{ replace: true }`. None of the survivors changes behaviour the brief
asks for (see Observations).
### Findings
none blocking.
### Done-when
- Routes table, 7 placeholder pages, Page not found with Dashboard link, D3 layout, footer service info — met:
  `shell/routes.ts`, `App.test.tsx` it.each over 7 URLs plus not-found test; footer assertions moved into App.test.
- App.test `/autonomics/runs?range=30d` → heading, aria-current, "Last 30 days", Summary click lands on
  `/summary?range=30d` — met (the test also proves non-range params are dropped).
- Date range pure functions, `useDateRange`, the listed cases, picker with `max` = today and a URL change — met:
  range.test / RangePicker.test; my validation and clamp mutations went red.
- `client.ts` getJson/ApiError/fetchStatus (no trailing `?`)/fetchSyncRuns/uploadFitIndexCsv, query keys,
  renderWithProviders and mocks — met (setup.ts stubs localStorage, ResizeObserver, matchMedia).
- StatusBarView per state, StatusBar URL `sync/runs?limit=1` — met (App.test asserts the exact URL).
- Upload button, hidden `accept=".csv,text/csv"` input, status region, invalidation, error text; theme toggle — met.
- tokens.test with ≥ 15 guard, no `--chart-*` — met (`grep -c chart index.css` → 0).
- API.md:31 reads `planned M2 (M2.8)` — met.
- `npm run build` 0 errors (built in the worktree); hex grep -E on changed `.tsx` → exit 1; no `dark:` variants — met.
- Hand mutations reported by the implementer — reported; I re-derived equivalents above.
- `make check` green (claimed); `make check-task` — not yet run, runs after this GO.
- Deep links: deployed app answers `GET /autonomics` and `/autonomics/summary` with 200 text/html, so the Dashboard
  link without a trailing slash reloads fine; dev and test both use base `/autonomics/` (vite.config.ts:39,60).
### Observations
- The picker test checks that the URL changes, not that it is a push: `{ replace: true }` survives. The code pushes.
- The file input is cleared after each pick (`event.target.value = ""`) so the same file can be uploaded again; no
  test covers it.
- A custom From picked more than 3660 days before To gives a URL that `resolveRange` refuses, and the picker drops
  back to "Last 90 days" without saying why. Hand-edited URLs with `to` in the future are accepted (only the inputs
  carry `max`).
- "Go to Dashboard" on Page not found drops the range query. The brief does not ask for it to be kept.
### Not reviewed
I did not open the app in a real browser in both themes. StrictMode double-render was checked by reading the code
only: the query client is held in `useState` and there are no effects with side effects.
