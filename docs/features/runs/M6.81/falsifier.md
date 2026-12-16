# M6.81 — falsifier

## Round 1 — c7803fab (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.81):** GO
**TASK (M6.82):** GO
**Experiment:** I mutated each fix's key line in the scratch worktree
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M6.81` and ran the tests that cover it; I expected every
mutation to go red in exactly the tests the claim says pin it. All seven went red in those tests and only those,
and every Done-when test command re-run in the tree was green.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | predicate → every DbException (old all-503) | Done-when 1 (M6.81) | caught: 42P01/42703/23505 red; 3/9 |
| E2 | duplicate the Warning call on the 503 path | Done-when 1 (M6.81) once | caught: Warning-count 1→2, 5 red; 4/9 |
| E3 | drop the ErrorBoundary wrapper from AppShell | Done-when 1 (M6.82) | caught: 3 boundary cases red; 179 pass |
| E4 | drop multiYear && in monthTicks | Done-when 2 (M6.82) | caught: plain-Jan red ("Jan '26"); 1/58 |
| E5 | gate → s.connect === false (invert) | Done-when 3 (M6.82) | caught: 2 dot-count tests red; 2/151 |
| E6 | drop the token-cancel guard | bug class: M6.81 cancel path | caught: CancelledRequest red; 1/9 |
| E7 | drop key={pathname} on the boundary | bug class: M6.82 nav reset | caught: nav-reset case red; 1/182 |

### Findings
none

### Outside the change
none

### Done-when
M6.81:
- handler matches IsTransient/08/53/57P → 503, else pass-through, warning on the 503 path — met: code read
  (`DatabaseExceptionHandler.cs`: cancel first, shared walk, LoggerMessage Warning with the cause type name only,
  fixed-title 503, pass-through returns false so the middleware logs the 500); tests 9/9 (re-run, exit 0);
  E1/E2/E6 show the tests bite; red at BASE is structural (ctor gained the logger param; make check's
  tests-fail-at-base INFO counts the 5 new tests as failing there)
- one shared chain walk — met: `Middlewares/DatabaseErrors.cs` Find (AggregateException-aware);
  `GarminSessionService.InfrastructureCause` is a one-line delegation, the duplicate walk is gone; both use it
- `_pending` comment matches reality; LogSaveFailed text — met: the comment now reads "Written under the gate; the
  status fast path in GetStateAsync reads it unlocked…" and GetStateAsync does read `_pending` before
  `_gate.WaitAsync` (no volatile, per the Amendment); LogSaveFailed reads "Saving the Garmin session state failed; …"
- API.md Development note — met: "In Development the developer exception page (`UseDeveloperExceptionPage`) shows
  the failure instead." plus the transient-503/logged-500 wording at both Amendment spots (:73-76, :101-104)
- test commands green — met: `*DatabaseExceptionHandler*` 9/9, `*GarminSession*` 45/45, ComponentTests `*DbOutage*`
  20/20 (re-run, exit 0; the DbOutage logs show the handler's warning end-to-end). The body's literal
  `--filter-class '*DatabaseException*'` ComponentTests filter → "Zero tests ran", exit 8: no ComponentTests file
  contains the string (the diff touches none; rg finds nothing), so it was vacuous at BASE too; the Amendment
  (wins) relocates the tests to Autonomics.Tests and keeps DbOutageComponentTests green. `make check` GREEN per
  the claim (not re-run: cost)
- falsifier experiment — met: E1 (the 42P01 case goes red)
- `make check-task` — pending: the implementer's gate after this round; the falsifier never runs it

M6.82:
- one ErrorBoundary inside the Suspense, Reload fallback, vitest case red at Base — met: `ErrorBoundary.tsx`
  (message "This page failed to load. Reload the app to try again.", button → `window.location.reload()`);
  `AppShell.tsx` wraps `<Outlet />` in the Suspense, `key={pathname}` (Amendment's nav reset); 3 test cases incl.
  nav-after-failed-chunk; red at BASE per the claim (3 failed); E3/E7 show the tests bite
- monthTicks plain-Jan test pinning existing behaviour — met: ThrottleStripView.test.tsx "shows plain January with
  no year in a single-year range" with the `// passes-at-base:` marker; E4 shows it fails without the gate while
  the multi-year test stays green
- otherDayValues only when connect; chart tests green — met: gate at `TimeSeriesChart.tsx:410`; seriesDot's
  `joined` reads `joinedDays` only in the `s.connect === true` branch, so the `[]` else is never read; charts
  green in the 462-test run; E5 shows the suite pins the gate
- vitest + make check green — met:
  `npx vitest run src/shell/ src/components/charts/ src/wellness/ src/throttle/` → 33 files / 462 tests,
  exit 0 (re-run); `make test-client` 1213 and `make check` GREEN per the claim (not re-run: cost)
- falsifier experiment — met: E3 (boundary removed → throws case red)
- `make check-task` — pending: the implementer's gate after this round

### Observations
- the round names c7803fab, the group's reviewed commits (686974f M6.81, c7803fa M6.82); main moved during the
  round with tools/workflow-only commits (skills, tools/check.py, registry, briefs — zero src/ changes), so the
  reviewed code is identical at every HEAD since
- the new Npgsql PackageReference in Autonomics.Tests.csproj sits outside the body's Touch list but is required by
  the Amendment's test file and disclosed in the claim — mechanical wiring, no contract moved
- the body's failing-example filter was vacuous even at BASE (see Done-when); the Amendment's relocation is what
  makes it meaningful, and the claim discloses the exit-8 result rather than hiding it

### Not reviewed
`make check`, `make check-task`, `make test-client` (claimed GREEN with outputs; the cheap Done-when commands were
all re-run); the tools/workflow commits after c7803fa (outside the group); visual baselines (the diff stat holds
no PNGs at all).
