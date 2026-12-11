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
- `ClientApp/visual/playwright.config.ts`, `*.spec.ts`: the projects `desktop` (1280x800) and `mobile` (375x812,
  touch), both light.
- `ClientApp/visual/baselines/<spec>/<name>-<project>.png`: the committed baselines.
- `ClientApp/visual/fixtures/`: synthetic data typed with `src/api/types.ts`; `routes.ts` maps method, path and exact
  query to a fixture; `fixtures.test.ts` (vitest) checks every fixture against `wireContract.json`.
- `ClientApp/visual/support/`: the request handler and the `test`/`expectShot` helpers.
- `/tmp/autonomics/<checkout>/visual/`: `dist`, results and the HTML report (never in the repository).

## Determinism rules
- The image tag `mcr.microsoft.com/playwright:v<X.Y.Z>-noble` and `@playwright/test` (pinned, no caret) move together.
- `Date` is frozen with `page.clock.setFixedTime(FROZEN_NOW)` before navigation (timers still run); the context uses
  `America/Los_Angeles`, `en-US` and the light theme; animations are disabled.
- Any request the fixtures cannot answer (an unknown API path or query, another origin, a missing file) fails the test
  with its URL: nothing reaches a real API or the network.
- `maxDiffPixels: 0` by default; a looser value is allowed per shot only with a comment saying why.
- Fixtures are invented (sine waves, a seeded generator); never data from `data/`, the POC or a real account.
- Keep full-page shots under 4,000 px and the matrix small: every viewport or theme multiplies the committed bytes.
- The built SPA is never run with the host's `node_modules` inside the container: only Playwright runs there.
