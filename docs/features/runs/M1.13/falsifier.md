# M1.13 — falsifier

## Round 1 — f62ab07 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the worktree `/tmp/autonomics/Autonomics/worktrees/falsify` at f62ab07 I applied 17 single-line
mutations with `perl` and ran only the matching vitest file each time. I expected each one to turn a named test red.
All 17 did. Ten were my own: (M1) throttle invalidation with `exact: true`, so history is no longer invalidated, red
in SettingsPage "saves the loaded settings…". (M2) `isPristine` always false, 2 red. (M3) no `setQueryData` on 200,
1 red. (M4) `aria-describedby` removed, 4 red. (M5) ThrottleCard passing `settings={null}`, red in ThrottleCard
"…window labels". (M7) "Fired" tone set to `text-good`, 2 red. (M11) an empty target sent as `Number("")` = 0,
2 red. (M12) window label taken from `minimumBaselineDays`, 1 red. (M14) `hasData` as `days.length > 0`, red in
"says so when no day has data". (M20) HRV status shown "of hrvStatusMinimumDays", 3 red. The other seven re-ran the
brief's list: the PUT body without `runClassification`, the strip range fixed at a 90-day `from`, `formatLocalDay` via
local `Intl` plus `new Date(day)`, strip verdict colour from `value < threshold`, a fractional day accepted, and the
`$.` prefix not stripped. Each turned its named test red.
### Findings
none blocking.
### Done-when
- ThrottleCardView: met. Code matches every listed element. 5 tests cover green, red with HRV only, unknown with
  nulls (each dash has a `title`), settings null, and fired above the threshold. Mutations M7, M12 and M20 were killed.
- ThrottleCard: met. Keys are `["throttle"]` and `["settings"]`, with no query string (client.test checks the URL).
  There is a URL-switching mock with both URLs and the 503 text. M5 was killed.
- ThrottleStripView: met. It has 4 rows, `flex-1 min-w-1` cells, `overflow-x-auto`, fills taken from condition and
  verdict only, an `aria-hidden` grid, titles in the "Thu, Oct 15: Red; HRV fired" form, an sr-only table with its
  caption, the counts, a legend, the first and last date, and the empty state. Mutations C4 and M14 were killed.
- ThrottleStrip and DashboardPage: met. A 30d request at the frozen clock sends `from=2026-11-10&to=2026-12-09`.
  DashboardPage renders the card and then the strip. C2 was killed.
- api/client.ts: met. `putJson`, the four fetchers and `ApiError.errors` are reused, not redefined. The tests cover
  the PUT method, URL, header and body, and a 400 that becomes `errors`.
- /settings view and page: met. 14 labelled `type="number"` inputs. Steps match the C# types (`int` gives 1;
  `double` multiplier and percentiles give `any`, checked against `SettingsValidator.cs`).
- Save behaviour: met. It covers disabled while pristine or saving, an empty or fractional throttle field (no PUT),
  an empty target as null, the exact PUT body with rules deep-equal, `getQueryState` invalidated for both throttle
  keys, a 400 on its field with the `$.` stripped, unknown keys in an alert, and the title or HTTP status. Mutations
  M1–M4, M11, C1, C5 and C6 were killed.
- Formatters: met. `formatLocalDay` is in `format/time.ts`, which the claim declares. The test stubs TZ with
  `vi.stubEnv` and proves it took effect (`new Date("2026-10-15").getDate()` is 14). C3 was killed.
- M1.12 placeholder tests: met. Only the `/` and `/settings` rows moved into their own tests. The shared fetch mock
  now also serves `/api/throttle`, which the claim declares.
- frontend-ux §5: build met (`npm run build` exit 0). The hex grep on changed `.tsx` printed nothing (exit 1). There
  is no `dark:` in throttle/ or settings/. I did not see either theme myself; that rests on the claim.
- Hand mutations: met. I re-ran all five from the brief and each went red.
- `make check` and `make check-task`: not run by me. Per the skill, the implementer runs these after this round.
  vitest gave 17 files and 156 tests, all passing, matching the claim.
- Scope: only `src/Autonomics/ClientApp/src` is touched (`git diff --stat` outside it is empty). `api/queries.ts`,
  `App.tsx` and `shell/DashboardPage.tsx` are the M1.12 places for keys, routes and pages.
### Observations
- `App.test.tsx` "renders the settings form on /settings" only asserts the heading, which is also there while the
  query is pending. Its shared mock answers `/api/settings` with `[]`, and `toValues([])` would throw if the test
  waited. It passes only because it ends before the fetch resolves. SettingsPage.test covers the real form.
- A 400 whose `errors` is `{}` shows no message at all: no field error and no alert. The server never sends this today.
- The `Value` tooltip for a null value or threshold always reads "the baseline window has too few days with data".
  For a null 3- or 7-day average the reason is the averaging window, not the baseline.
- A field error stays visible after the user edits that field, until the next Save.
### Not reviewed
I did not view either theme in a browser (rests on the claim). I did not run `make check` (the claim says GREEN).
