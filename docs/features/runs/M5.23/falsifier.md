# M5.23 — falsifier

## Round 1 — e401e043 (first pass)

**CODE:** n/a (T1)

**Class:** -

**TASK:** GO

**Experiment:** I made four mutations in `/private/tmp/autonomics/Autonomics/worktrees/falsify-M5.23` and ran the
Done-when vitest command each time. Moving `<GettingStartedCard />` above `<ThrottleCard />` in `DashboardPage.tsx`:
"shows Getting started under the verdict when no wellness day exists" failed ("expected +0 to be truthy", the position
assertion). Changing the lookback to `addDays(today, -MAX_RANGE_DAYS)`: both new DashboardPage tests failed on
`from=2016-12-01` instead of `from=2016-12-02`. Weakening the guard to `wellness.data === undefined`: "keeps Getting
started away when only the dashboard range is empty" failed with a visible "Getting started" heading. Reverting the
Body notice to `"No readings yet"`: "says No readings yet when there is no reading at all" failed. Every mutation went
red on the test that owns it, and `git status --porcelain` was clean after each `restore`.

### Findings

None blocking.

### Done-when

- vitest on the four files passes and the new/changed tests fail on Base — met:
  `npx vitest run src/dashboard/GettingStartedCard.test.tsx src/shell/DashboardPage.test.tsx src/body/BodyPage.test.tsx`
  `visual/fixtures/fixtures.test.ts` (from `src/Autonomics/ClientApp`) → "Test Files 4 passed (4) /
  Tests 36 passed (36)".
  The red-at-Base half is proven more strongly by the four mutations above: each new or changed assertion fails when the
  behaviour it names is wrong (placement, lookback window, show-guard, Body sentence), so none of them is
  self-satisfying.
- `make visual` then `make visual-accept`, exactly four added baselines, none modified or deleted — met:
  `git diff af99406..HEAD --stat -- '*.png'` lists only the four added
  `empty-dashboard-{desktop,mobile}-{light,dark}.png` (all `Bin 0 -> …`, no M or D), and `git show --stat e401e04`
  shows those four and nothing else, so the accept is its own commit. I opened
  `empty-dashboard-desktop-light.png` and `empty-dashboard-mobile-dark.png`: the card sits between "Condition
  Unknown" and "Readiness Throttle by day", step one reads "Garmin is connected." as the amendment requires, the
  upload control is the third list item, and no e-mail, display name, host or path is visible.
  `docs/features/visual-testing.md`'s `empty` row carries both the new answer text and "dashboard (the Getting
  started card)".
- `make check` green, then `make check-task` green — partially shown: `make check` is claimed green and I did not
  re-run it (the skill says not to redo what it checks); `make check-task` is step 7 and runs after this round, so no
  round can require it. Not a falsifier blocker.

### Observations

- The container's mapping from `auth.data?.status` to the view's `garmin` prop is only exercised for `expired`. I
  deleted the `status === "notConfigured" ? "notConfigured"` branch in the worktree and the whole unit set still
  passed (`npx vitest run` on the four files plus `src/App.test.tsx` → "Tests 61 passed (61)"), so the amendment's
  third wording is proven at the view but not at the wiring. The amendment asks for a test "next to the other two
  step-1 cases", which exists, so this is informational.
- `GettingStartedCard.tsx` reads `todayIn(new Date(), useTimeZone())` directly, which is what the amendment specifies
  while M6.17 is unlanded.

### Not reviewed

- I did not re-run `make visual`, `make visual-accept`, `make check` or `make check-task` (Playwright container and repo
  locks; the implementer runs them at step 7). I read the committed baselines instead, and the "no M, no D" shape of
  the accept is the evidence that the card stayed hidden in the other scenarios.
- I did not re-derive the red-at-Base run by checking out `af99406`; the mutations above cover the same ground more
  precisely.
- Only `empty-dashboard-desktop-light.png` and `empty-dashboard-mobile-dark.png` were opened; the dark desktop and
  light mobile baselines were checked only by size and by the clean `git show --stat`.