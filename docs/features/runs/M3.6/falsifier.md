# M3.6 — falsifier

## Round 1 — cd104d12 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** In my worktree I renamed the `settings` fixture route to `settings-x` (the SPA's `GET /api/settings`
becomes unmapped) and ran `make visual-accept`; I expected the run to fail and leave the baselines alone; it failed
("2 failed", both `No fixture answers GET http://autonomics.visual/autonomics/api/settings"`) but had already rewritten
both `dashboard-*.png` (`git status`: M, M) with the 501 error state, and printed no "Baselines changed" list.
Other experiments: (a) removing `page.clock.setFixedTime` and deleting the mobile baseline: `make visual` 2 failed,
desktop with the unmapped `throttle/history?from=2026-09-12&to=2026-12-10` (real clock) named by URL, mobile with
"A snapshot doesn't exist", baseline not written; (b) the same unmapped `settings` route with the teardown
`expect(unmapped)` neutered: 2 failed on pixels (2686 px desktop, height 1502 vs 1482 mobile), so `maxDiffPixels: 0`
catches it independently; (c) deleting `blobDatabase` from the `status` fixture: `fixtures.test.ts` red (keys differ
from StatusResponse) and `tsc -b` red (TS2741); an unused, badly spaced const in `dashboard.spec.ts`: tsc TS6133,
eslint no-unused-vars and prettier --check all red; (d) `make visual` at HEAD in a fresh worktree: 2 passed against the
implementer's baselines (byte-identical across runs and checkouts), tree clean.
### Findings
1. `make visual-accept` writes baselines of a failing run and does not list them. The unmapped-request check runs in
   the fixture teardown, after `toHaveScreenshot` has already written the PNG under `--update-snapshots=changed`;
   `run.sh` then exits on `status != 0` before the `git status` listing. Result: an accept with an unmapped request
   (or any other post-shot failure) leaves error-state baselines modified in the tree, unlisted, contrary to "prints
   every added, changed and deleted PNG". — in a worktree: rename the `settings` route in
   `visual/fixtures/routes.ts`, `make visual-accept`, `git status --short` shows both PNGs `M` — smallest fix: in
   `expectShot`, assert the collected `unmapped` list is empty before calling `toHaveScreenshot` (keep the teardown
   check for requests after the shot), and in `run.sh` print the A/M/D list also when the accept run fails.
### Done-when
- `make visual` twice, clean tree — met: my run at HEAD in a fresh worktree 2 passed, `git status` clean; container
  mounts `/app` read-only in compare mode, so no repo write is possible.
- 1 px CSS change fails / accept rewrites only affected PNGs / revert restores bytes — met by the implementer's
  evidence; independently my fixture change failed both shots with a diff in the report (`expB.log`).
- Unmapped-request rule proven by a passing test — met: `fixtures.test.ts` `answerApi` cases (path, query, method,
  outside path, URL in the message); and live in the browser by experiment (a).
- Orphan pruning and `ONLY` skip — met by the implementer's evidence; code path read (`produced.txt` vs `find`).
- Dashboard baselines committed, size stated — met: 98,675 + 96,233 bytes (about 195 KB; the claim says 196 KB).
- `fixtures.test.ts` checks wire keys, fails on Base — met: experiment (c); the folder does not exist at a457d63.
- `tsc -b`, eslint, prettier cover `visual/` — met: experiment (c).
- `docs/features/visual-testing.md`, `make check` green — doc present and accurate; `make check` not re-run by me
  (implementer's claim); `make check-task` is the implementer's next step.
### Observations
- `make visual` exits 2 on a diff (make's own code for a failed recipe); `run.sh` exits 1. The brief's Contracts and
  the doc say "exit 1"; true of the script, not of `make`. Every make target in the repo behaves the same.
- `vite.config.ts` is outside the brief's Touch list; the change (exclude `visual/**/*.spec.ts` from vitest) is needed
  so vitest does not pick up the Playwright specs, and the claim names it.
- The falsify worktree `worktrees/falsify-M3.6` held two-hour-old uncommitted mutations from an earlier session
  (clock unfrozen, mobile baseline deleted); I used them for experiment (a) and did the rest in
  `worktrees/falsify-M3.6-r1`.
- All runs share `/tmp/autonomics/Autonomics/visual` (out dir keyed on the main checkout), so two concurrent runs from
  different worktrees would clobber each other's `dist`/report; fine with one lane.
### Not reviewed
Re-running the ONLY/orphan and 1 px CSS sequences myself (taken from the claim); `make check`.

## Round 2 — eacf745e (re-check of round 1)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** At eacf745e in my worktree falsify-M3.6-r1 I renamed the settings route to settings-x again and ran
`make visual-accept`. I expected it to fail with the baselines left alone, and that is what happened: 2 failed, URL
named, no PNG changed. Then I replaced the new pre-shot `expect(unmappedRequests.get(page), …)` with
`void unmappedRequests` and accepted again: both PNGs were rewritten (`git status`: M, M), so the new line is what
holds. But the "baselines changed so far" listing printed fatal: … is outside repository at
'<repo>' and the script exited 128. I then ran a clean make visual-accept at HEAD in
the same worktree: 2 passed, then the same `fatal` with exit 128, and nothing was listed.
### Missed earlier
1. `run.sh` runs `git -C "$repo" status … -- "$baselines"`, where `$repo` is the main checkout (the first
   `worktree list` line) and `$baselines` is inside the worktree being run. In any linked worktree, which includes
   every lane worktree (the brief's "Mounts that survive lane worktrees (M4.11)"), git refuses the path. So
   `make visual-accept` exits 128 after a fully successful accept and never prints the A/M/D list. Both the success
   path and the new failure path are affected. — in a linked worktree at eacf745e: `make visual-accept` → `2 passed`,
   `fatal: … is outside repository`, `Error 128` — smallest fix: run the listing with `git -C "$client"` (the
   worktree's own repo). `$repo` stays right only for the `/tmp/autonomics/<checkout>/visual` out-dir name.
### Re-check of round 1
- Finding 1 (accept writes unlisted error-state baselines): fixed. The pre-shot assertion stops the write (shown
  above), and the failure path tries to print the list. In the main checkout that works. In a linked worktree it hits
  the finding above.
- `make visual` at eacf745e in my worktree after restoring my mutations: 2 passed, tree clean.
### Done-when
Unchanged from round 1 (all met in the main checkout). The accept listing fails only outside the main checkout, so I
class it as CODE, not TASK.
### Observations
Same as round 1. Also, the new `WeakMap` lookup returns `undefined` for a page that was not set up by the fixture.
`toEqual([])` then fails, which is the safe direction.
### Not reviewed
none

## Round 3 — 2e092889 (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 2e092889 I worked in my linked worktree falsify-M3.6-r1, where round 2 hit fatal … outside
repository, exit 128. I changed py-6 to py-[25px] in AppShell.tsx <main>, added an orphan old-mobile.png (a
copy) to the baselines and removed dashboard-desktop.png from the index, then ran make visual-accept. I expected
exit 0, the orphan deleted and an A/M/D list with no fatal. That is what I got: exit 0, 2 passed,
orphan deleted: visual/baselines/dashboard.spec.ts/old-mobile.png, and the list printed the desktop PNG as D plus
A (index removed, file rewritten) and the mobile PNG as M. I then restored the worktree to HEAD; it is clean.
### Findings
none
### Re-check of round 2
- Missed-earlier finding (listing fails in linked worktrees): fixed. Both listings use `git -C "$client"`, shown
  above on the success path. The failure path is the same command, and round 2 already showed it runs.
- Round 1 finding stays fixed (the pre-shot assertion is unchanged since eacf745e).
### Done-when
Unchanged from round 1: all met.
### Observations
In the A/M/D list, `sed` remaps only unstaged codes (`??`, ` M`, ` D`); staged entries show git's raw codes (`D `,
`M `). It is still readable.
### Not reviewed
none
