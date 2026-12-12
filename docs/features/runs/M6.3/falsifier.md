# M6.3 — falsifier

## Round 1 — e18a788d (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I moved the JSON rule above the Origin rule in `SameOriginMiddleware.InvokeAsync` (worktree
falsify-M6.3); I expected `ForeignOriginShouldBeRefusedBeforeTheContentTypeAsync` to go red; all 23 unit tests and
all 80 `EndpointInventoryComponentTests` stayed green. Two more mutations: comparing `uri.Host` instead of
`Authority` (port-blind) turned 2 unit tests red, as it should; reducing the safe-method list to GET only stayed green
(see Observations).

### Findings
1. The brief's Failing example fixes the order ("`text/plain` → after: `403` (Origin first)"), and the unit test
   `ForeignOriginShouldBeRefusedBeforeTheContentTypeAsync` is named for it but cannot fail: the `Request` helper sets
   `ContentType = "application/json"`, so the JSON rule never fires in it, and every component foreign-Origin case
   sends JSON through `Build`. Reversing the two rules (a foreign-Origin `text/plain` reprocess then answers `415`
   instead of `403`) is invisible to the suite. —
   `dotnet test src/Autonomics.Tests -- --filter-class "*SameOriginMiddlewareTests"` with the rules swapped: 23 pass —
   smallest fix: in that test set `context.Request.ContentType = "text/plain";` (or `null`) before `InvokeAsync`,
   and assert the problem type is `urn:autonomics:problem:cross-origin`.

### Done-when
- Inventory theory 403 + problem type, own-Origin not 403 — met:
  `EveryUnsafeSpaRouteWithAForeignOriginShouldAnswer403Async` and `...WithTheOwnOriginShouldNotAnswer403Async`
  (asserts `503`, stronger than not-403); lane run 84 passed.
- Internal route with foreign Origin same as without; sync 415 (no content, empty `text/plain`); reprocess 415
  (`text/plain`), JSON `{}` not 415 — met: component tests present, green in the lane run above.
- `SameOriginMiddlewareTests`: GET passes, `null` and unparsable refuse, default port equality, different port
  refuses, allow-list passes, internal passes, non-`/api` passes — met: 23 pass; the port mutation turns 2 red.
- `client.test.ts` asserts `Content-Type: application/json` on `startSync` — met:
  `npx vitest run src/api/client.test.ts` 27 passed; the `toMatchObject` with `headers` cannot match
  the Base call (no headers).
- Existing tests send `application/json` (SyncNow four calls, inventory `Build` case `api/sync/garmin`) — met: diff.
- API.md §1 — met: Origin rule, JSON rule, 403/415, problem type, internal exemption and the stale-tab 415 named.
- `make visual` green, no baseline change — `git diff 113ed696 --stat` lists no PNG; visual run taken from the claim.
- `make check` / `make check-task` — not run by the falsifier (the implementer runs them after the stamp).

### Observations
- Reducing the safe-method skip to `IsGet` only stays green: no unit case for HEAD, OPTIONS or TRACE with a foreign
  Origin. The brief's Done-when names only GET, so informational; a HEAD/OPTIONS row in the GET theory would pin it.
- The 415 problem has no `type`; the brief asks only for a problem document, so fine.
- Scope matches the brief's Touch list exactly; Program.cs registration is right after `ApiTokenMiddleware`.
- No images added since BASE.

### Not reviewed
- The end-to-end suite and Traefik `Host` pass-through (belongs to `make check-batch`).

## Round 2 — fad4a36f (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At fad4a36f I again moved the JSON rule above the Origin rule in `SameOriginMiddleware.InvokeAsync`
(worktree falsify-M6.3); I expected `ForeignOriginShouldBeRefusedBeforeTheContentTypeAsync` to go red; it did
(1 of 23 failed). Restored: 23 of 23 pass, worktree clean.

### Findings
none. Round 1 finding 1 is fixed: the test now sets `text/plain` and asserts the cross-origin problem type, so it
pins the Origin-first order.

### Done-when
- Unchanged since round 1 (all met); the only change since e18a788d is the one unit test
  (`git diff e18a788d..fad4a36f --stat`: 1 file, 3 insertions, 1 deletion); unit suite 23 pass at fad4a36f.

### Observations
- As in round 1: no unit case for HEAD, OPTIONS or TRACE with a foreign Origin (informational).

### Not reviewed
- The end-to-end suite and Traefik `Host` pass-through (belongs to `make check-batch`).

## Round 3 — 0fcbf80d (re-check after relane)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 0fcbf80d I moved the JSON rule above the Origin rule in `SameOriginMiddleware.InvokeAsync`
(worktree falsify-M6.3); I expected `ForeignOriginShouldBeRefusedBeforeTheContentTypeAsync` to go red; it did
(1 of 23 failed). Restored: 23 of 23 pass, worktree clean.

### Findings
none. The Scope files are byte-identical to the reviewed fad4a36f: `git diff fad4a36f HEAD --stat` limited to the
ten Scope paths is empty. Main brought `ReprocessComponentTests.cs` (projector version 2 to 3 in one assertion,
request unchanged, so it does not touch the JSON rule) plus a projector, strength SPA view and four strength
baselines, all outside this task.

### Done-when
- Unchanged since round 1 (all met): the code under review equals fad4a36f; unit suite 23 pass at 0fcbf80d.

### Observations
- As in round 1: no unit case for HEAD, OPTIONS or TRACE with a foreign Origin (informational).

### Not reviewed
- The end-to-end suite and Traefik `Host` pass-through (belongs to `make check-batch`).

## Round 4 — 78b9abf8 (re-check of round 3, on main)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 78b9abf8 I moved the JSON rule above the Origin rule in `SameOriginMiddleware.InvokeAsync`
(worktree falsify-M6.3); I expected `ForeignOriginShouldBeRefusedBeforeTheContentTypeAsync` to go red; it did
(1 of 23 failed). Then, restored, I deleted `app.UseMiddleware<SameOriginMiddleware>();` from `Program.cs` to stand
in for BASE and ran `EndpointInventoryComponentTests`; I expected only the two named red tests to fail; 11 of 80
failed: `EveryUnsafeSpaRouteWithAForeignOriginShouldAnswer403Async` (8 cases) and
`SyncAndReprocessWithoutJsonShouldAnswer415Async` (3 cases); the three marked guards passed. Restored, worktree clean.

### Findings
none. `git diff 9dd0eab1..HEAD` adds only three `// passes-at-base:` comments, each the first line of a test body
(the placement `tools/check.py` reads). Each reason is honest: the guard passes at BASE by design (own Origin not
403, internal route ignores Origin, JSON reprocess not 415), and the red test it names exists and fails without the
middleware, as shown above.

### Done-when
- Unchanged since round 1 (all met); no code changed since 0fcbf80d, only test comments.

### Observations
- As in round 1: no unit case for HEAD, OPTIONS or TRACE with a foreign Origin (informational).

### Not reviewed
- The end-to-end suite and Traefik `Host` pass-through (belongs to `make check-batch`).
