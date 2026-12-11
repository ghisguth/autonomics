# M1.36 — falsifier

## Round 1 — 720441c3 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In worktree `falsify-M1.36` (HEAD 720441c3) I applied 11 one-line mutations, one at a time, and ran
`npx vitest run src/settings` (or `src/api`). I expected each to turn at least one test red, and every one did:
A `affectedRange` next = `later[0]` instead of the minimum (hrZones.test "before the oldest" + SettingsPage add case);
B Retry sends `{from:null,to:null}` (SettingsPage retry case); C `clearOutcome()` dropped from submit ("clears a failed
reprocess"); D `setEditing(null)` dropped on save success (3 SettingsPage cases); E range computed from `[]` instead of
the loaded list (3 SettingsPage cases); F `encodeURIComponent` removed (client.test); H the hr-zones invalidation
removed ("appends a percentMax profile ... refreshes"); K Retry `disabled={reprocessing}` removed (view retry case);
L the `activityResources` invalidation removed (refresh case); M submit no longer disabled while reprocessing (view
reprocessing case); N `setReprocessFailure(null)` dropped on reprocess success (retry case). Baseline: 146 passed.
### Findings
none
### Done-when
- Edit per row (Pencil, h-11, `Edit <validFrom>`), `toValues`, read-only muted date with ignored onChange, edit heading,
  "Save changes", Cancel, "Add a profile" — met: HrZonesSectionView.tsx diff; view tests; mutations D, K, M.
- POST any date / PUT `settings/hr-zones/<encodeURIComponent>` same body — met: client.test (mutation F); PUT route in
  `SettingsController.cs:120` matches the brief's shape (`hr-zones/{validFrom}`, 404, body/route mismatch 400).
- After 200/201: hr-zones invalidated, empty Add mode, ranged reprocess with `addDays(next,-1)` / null, status wording,
  "Reprocessing activities…", submit disabled — met: mutations A, D, E, H, M; `next` comes from the list loaded before
  the write (`affectedRange(profiles.data, …)` at submit time), as the trap asks.
- Reprocess failure alert + RefreshCw Retry with identical range, disabled while running, new save clears it,
  `plural`, activityResources moved to `api/queries.ts` and imported in both sections — met: mutations B, C, K, L, N;
  view test "1 activity".
- Save errors 400/409/404, no reprocess after a failed save — met: SettingsPage 409 and 404 cases assert
  `reprocessBodies()` empty.
- vitest files named in the brief — met; all new tests import symbols absent at BASE.
- `make test-client`, `npm run build`, hex grep — hex grep on changed .ts/.tsx: no match (exit 1); `tsc` clean;
  settings+api vitest 146 passed. `make test-client`/`npm run build` not re-run in full (claim: 569 passed, build ok).
- `make check` / `make check-task` — check claimed green; check-task is the implementer's next step.
### Observations
- Known deviation (Retry only after a failure, disabled while running, alert and "Reprocessing activities…" both
  visible during a retry): consistent with the brief's wording ("disabled while a retry runs"); acceptable. The stale
  failure alert next to the running status is a small UX wrinkle the user may want cleared at review.
- `activityRows ?? 0` reads a null count as 0; the activities scope always fills it, so harmless.
- Scope matches the brief's Touch list exactly (10 files, all under ClientApp/src); no C#, types.ts or docs touched.
### Not reviewed
Full `make test-client` and `npm run build` (left to the claim and check-task); visual styling in a browser.

## Round 2 — e51026da (NEW ROUND after make land)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I checked out e51026da in `falsify-M1.36` and re-applied mutation A (`affectedRange` next =
`later[0]`); I expected the same two reds as in round 1; hrZones.test "before the oldest" and the SettingsPage add
case failed (2 failed, 59 passed), and the unmutated settings+api run gives 146 passed.
### Findings
none
### Done-when
- Unchanged since round 1: `git diff 3c7879ed 720441c3` and `git diff c04d64f6 e51026da` are byte-identical (`cmp`),
  and `git diff 720441c3 e51026da -- src/Autonomics/ClientApp` is empty.
- Incoming M3.10 (`git diff --stat 3c7879ed c04d64f6`): Makefile `db-restore` target, `deploy/scripts/`,
  infra docs, `tools/tests/test_manifests.py` and workflow files. Nothing under ClientApp. The Makefile hunk only
  changes `db-restore`, not `test-client` or `build`, so it does not interact with M1.36.
### Observations
Round 1 observations still apply.
### Not reviewed
none beyond round 1
