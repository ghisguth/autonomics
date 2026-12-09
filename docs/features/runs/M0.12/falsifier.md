# M0.12 — falsifier

## Round 1 — 7a606ac (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M0.12):** GO
**TASK (M0.13):** GO
**Experiment:** In a worktree at 7a606ac I (a) deleted the `app.MapFallback("/api/{**slug}", …)` line; I expected the
three UnknownApiRoute theory cases to go red; all 3 failed, the rest passed. (b) Restored it, deleted
`MapFallbackToFile("index.html")` and the factory's `Logging:LogLevel:Default=Warning` line, and added a throwaway test
logging one Warning and one Information through the app's ILoggerFactory; I expected both SPA-route cases red and info
lines back; both SPA cases failed, and the ComponentTests output grew to 105 lines with 59 `info:` lines. With the
logging line in place the same probe printed the Warning and suppressed the Information (a real warning still shows).
(c) A broad `MapFallback("{**slug}")` 404 did NOT break the SPA tests: `{*path:nonfile}` outranks it; not a defect.
### Findings
none
### Done-when
- M0.12 `make test` prints only runner lines and summary — met: `make test` at 7a606ac in the worktree, exit 0,
  33 lines, 0 lines matching `info:|warn:|fail:|━|█`, 61 tests passed; before.log (140 lines) shows the Lifetime,
  request, WebRootPath and Seeder progress-bar/ERROR lines that are now gone.
- M0.12 a real warning still shows — met: probe experiment (b), `warn: Falsify.Probe[0] FALSIFY-WARNING-VISIBLE`
  printed, info suppressed. MockGarmin uses SetMinimumLevel(Warning), same effect.
- M0.12 no assertion weakened, no test removed, Seeder stdout contract unchanged — met: diff touches only test files
  for M0.12 (`git diff 6fbdcb9 HEAD --stat`), no Seeder production file; assertions unchanged.
- M0.12 line counts before/after in the report — met in the claim (140 -> 33), reproduced 33 at HEAD.
- M0.13 red first, 404 ProblemDetails for `/autonomics/api/nope` and `/api/nope` — met: experiment (a).
- M0.13 SPA routes still return index.html, asserted — met: experiment (b) turns both cases red.
- M0.13 401 first for unknown `/api/internal/...` without the token — met: test present and green at HEAD.
- `make check` / `make check-task` — not run by the falsifier (implementer runs check-task after the stamp).
### Observations
- The temp wwwroot under `$TMPDIR/autonomics-tests/` is removed on dispose (no `wwwroot-*` left after the run).
- `MapFallback("/api/{**slug}")` also catches a known /api route hit with a wrong method (404, not 405); before the fix
  this returned index.html, so it is an improvement, not a regression.
- The Seeder host component test now discards the console, so its `ERROR` lines are no longer visible; they were never
  asserted.
- Working tree has an unrelated uncommitted change to `docs/features/briefs/M0.3.md` (not in the two commits).
### Not reviewed
`make check` and `make check-task` (not the falsifier's to run).
