# Visual testing

`make visual` renders the built SPA in a pinned Linux Chromium, with the clock frozen and every API request answered
from committed fixtures, and compares full-page screenshots with the baselines committed in the repository. It is
the answer to "does it still look right at 375 px and at 1280 px", asked without a deployment, a database or a network.

## Commands
| Command | Does |
| :-- | :-- |
| `make visual` | builds the SPA, runs the suite in the container, exits 1 on any diff and prints the report path |
| `make visual-accept` | takes the new screenshots as the baselines, deletes orphaned ones, lists every A/M/D file |
| `make visual-report` | opens the HTML report (baseline, actual, diff) of the last run |
| `ONLY=<grep>` | on `visual` and `visual-accept`: only the matching tests; `visual-accept` then never prunes |

Docker is the Rancher Desktop one; if it is not running the commands exit 1 with "start Rancher Desktop".

## Accepting a change
Run `make visual`, open `make visual-report`, check that every diff is intended, then `make visual-accept` and commit
the listed PNGs with the change that caused them. Baselines come only from the container: fonts, native controls and
anti-aliasing are fixed by the image, so a host run is for debugging and never compares.

## Layout
- `ClientApp/visual/playwright.config.ts`, `*.spec.ts`: the projects `desktop-light`, `desktop-dark` (1280x800) and
  `mobile-light`, `mobile-dark` (375x812, touch). A project named `*-dark` writes `"dark"` under `autonomics_theme`
  before the first paint. Specs: `pages.spec.ts` (the eight routes and the non-default Wellness and Body families),
  `scenarios.spec.ts` (the variants below), `interactions.spec.ts` (the Garmin login dialog).
- `ClientApp/visual/baselines/<spec>/<name>-<project>.png`: the committed baselines.
- `ClientApp/visual/fixtures/`: synthetic data typed with `src/api/types.ts`, one module per page (`wellness.ts`,
  `runs.ts`, `strength.ts`, `body.ts`, `summary.ts`, ...); `routes.ts` maps method, path and exact query to a fixture
  per scenario (Wellness has one route per family, keyed by that family's `metrics` list); `catalog.ts` lists every
  route in every scenario; `fixtures.test.ts` (vitest) checks each against `wireContract.json`, that every GET in
  `src/api/client.ts` has a route, and that the red-day and normal dashboard baselines differ.
- `ClientApp/visual/support/`: the request handler and the `test`/`expectShot` helpers.
- `/tmp/autonomics/<checkout>/visual/`: `dist`, results and the HTML report (never in the repository).

## Scenarios
A spec selects a variant of the fixture set with `test.use({ scenario })`; `normal` is the default. A scenario changes
only the answers of the API, never the page.

| Scenario | Answers | Shots |
| :-- | :-- | :-- |
| `normal` | the 90-day default range, today Green | the 8 routes (4 projects), Wellness and Body families (light) |
| `red-day` | today's throttle Red (HRV and sleep fired) | dashboard |
| `empty` | every range endpoint with its empty shape ("No data in this range"); the 3660-day summary has no wellness day, today's throttle Unknown | summary, wellness, dashboard (the Getting started card), `empty-body-tape` (desktop and mobile, light) |
| `garmin-expired` | `auth/garmin/status` is `expired`: re-auth banner, Sync now disabled | dashboard, login dialog |
| `api-error` | `throttle` and `runs/comparisons` answer a 500 problem detail | dashboard, runs (wait for `[role="alert"]`) |

The fixtures follow a weekly pattern (runs Tuesday, Thursday and Saturday, strength Monday and Friday, scale Monday
and Thursday, tape every second Sunday) with a five-week weigh-in gap and a few days without a wellness row, so the
time axes and weekly views have real content and real holes. A baseline of a known product defect is committed as it
is; its fix lists the PNGs that change.

## Determinism rules
- The image tag `mcr.microsoft.com/playwright:v<X.Y.Z>-noble` and `@playwright/test` (pinned, no caret) move together.
- `Date` is frozen with `page.clock.setFixedTime(FROZEN_NOW)` before navigation (timers still run); the context uses
  `America/Los_Angeles`, `en-US` and the light theme; animations are disabled.
- Any request the fixtures cannot answer (an unknown API path or query, another origin, a missing file) fails the test
  with its URL: nothing reaches a real API or the network.
- Every pixel must match: `maxDiffPixels: 0` and the per-pixel YIQ distance no greater than `SHOT_THRESHOLD` (0.05);
  a looser value is allowed per shot only with a comment saying why.
- Fixtures are invented (sine waves, a seeded generator); never data from `data/`, the POC or a real account.
- Keep full-page shots under 4,000 px (a taller page is cut at 4,000 px by `expectShot`) and the matrix small: every
  viewport or theme multiplies the committed bytes. Families and the login dialog are shot in light themes only.
- The built SPA is never run with the host's `node_modules` inside the container: only Playwright runs there.
