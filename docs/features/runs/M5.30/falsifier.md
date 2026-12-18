# M5.30 — falsifier

## Round 1 — 0fa666df (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I neutered every line the diff adds to production code in the scratch worktree: a non-example
registry in `deploy/site.env`, the read order and the fallback of `deploy/scripts/site.sh`, the fail-closed guard
and the profile strings of `deploy/scripts/deploy.sh`, the `-include` line and the `db-backup` guard of the
`Makefile`, the `prod-local` skaffold profile and an `upload-artifact` step of `ci.yml` — and rendered the
kustomize overlays with a throwaway override, never one in `<tree>` or `<repo>`. I expected every mutation to
turn its named test red and the overridden values to appear in the rendered manifests; that is what happened:
13 experiments, every added production line caught or provably equivalent, no survivor, and `deploy/kustomize/prod`
renders cleanly without the override file.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | site.env REGISTRY -> registry.private.test | Done-when 1 (a) | caught: neutral-values test red, 2 green |
| E2 | site.sh loop reads site.local.env first | fix: deploy/scripts/site.sh:10 | caught: override test red |
| E3 | site.sh drop the -n fallback guard | fix: deploy/scripts/site.sh:13 | caught: fallback assert red (exit 2) |
| E4 | delete deploy.sh fail-closed block | fix: deploy/scripts/deploy.sh:23-27 | caught: refuses-without-override red |
| E5 | deploy.sh profiles back to prod,/prod,verify | fix: deploy/scripts/deploy.sh:34-35 | caught: profile tests 2 red |
| E6 | Makefile drop -include deploy/site.local.env | fix: Makefile:12 | caught: include+override+tls tests 4 red |
| E7 | Makefile drop db-backup prod-guard | fix: Makefile:385 | caught: refuse subtest db-backup red |
| E8 | skaffold drop prod-local profile | fix: skaffold-autonomics.yaml:53-60 | caught: merge test errors, Sync 1/16 red |
| E9 | ci.yml add upload-artifact step | Done-when 8 (b) | caught: test_ci no-publish test red |
| E10 | kustomize prod-local + temp override | Done-when 2 (c) | caught: override rule+CLUSTER render; key gone rc1; prod rc0 |
| E11 | new tests vs BASE tree (scratch) | Done-when 9 | caught: 34 failures at BASE (claim 30+5), 143 OK HEAD |
| E12 | full tools suite, scratch worktree | Done-when 11 | caught: 7 errs = test_check .venv absent; 235 OK linked, rest green |
| E13 | site.sh drop the continue branch | fix: deploy/scripts/site.sh:11 | equivalent: sed silent, found empty, -n skips; same output |
### Findings
none
### Outside the change
none
### Done-when
- (`M5.30`) neutral `site.env` + `cp` header, `site.example.env` retired — met: grep of
  `^AUTONOMICS_REGISTRY=.*\.example$` -> `AUTONOMICS_REGISTRY=registry.example` rc 0;
  `git ls-files deploy/` -> one site file; E1 kills the neutral-value test
- (`M5.30`) `.gitignore`, `-include`, `site.sh` override, `kustomize/prod-local`, skaffold profile,
  `deploy.sh` profiles + Amendments 1-2 — met: E2-E8, E10; guard audit: every recipe target naming
  `CTX_PROD` carries `@$(prod-guard)` (17, matching `PRODUCTION_TARGETS`), `TARGET=prod` data targets
  reach only the database through the port-forward (`PF_CHECK` + `DATA_LOCK`), `deploy.sh` refuses
  before the resource lock and skaffold, `prod` renders without the override
- (`M5.30`) docs explain the override, no stale example instructions — met: DEPLOY/LOCAL-DEV/SECRETS/README
  diffs; `git grep site.example.env` outside `docs/features` hits only `docs/infra/PUBLIC-EXPORT.md:45`,
  kept by Done-when
- (`M5.32`) parity tooling removed — met: `git grep -n poc_parity` with the two exclusions rc 1;
  `grep -c parity Makefile` -> 0; `make help` rc 0; POC-PORTING §5 and the `helpers.py` import gone;
  suite green (E12)
- (`M5.33`) `SECURITY.md` — met: read: no-login LAN-only, private report via the Security tab, never a
  public issue, `main` only, plain text, no badges
- (`M5.33`) `CONTRIBUTING.md` — met: read: single maintainer, issues welcome, PRs by agreement first,
  `make bootstrap`/`check`, AGENTS.md workflow, never-commit-personal-data, no badges
- (`M5.33`) README links both — met: diff adds both table rows
- (`M5.34`) read-only `ci.yml` — met: read: push + pull_request, `ubuntu-latest`, top-level
  `permissions: contents: read`, no secrets/publish/upload/docker, `global.json`, Node 22, Python 3.12,
  the five make targets; `test_ci` green; E9 kills
- red-first tests — met: E11 (red at BASE, green at HEAD)
- falsifier experiments (a)(b)(c) — met: E1, E9, E10, all in the scratch worktree; no `site.local.env`
  created in `<tree>` or `<repo>` (lane status clean)
- `make check` + `check-task`, build/test/test-py/test-client proven — met: `make check` green after
  every commit per claim (not re-run); build via check (C# build); test-py via E12; `SyncScheduleTests`
  16/16 at HEAD (dotnet, scratch worktree). pending: `make test`, `make test-client` and
  `make check-task` — check-task on main after land runs the C#/Python/vitest suites; the diff touches
  no `src/` or SPA production code
### Observations
- `deploy/scripts/site.sh` flips 100644 -> 100755 in the diff; the file is sourced, never executed, so the
  bit changes nothing (the claim does not mention it)
- `site_value`'s missing-key error still names only `deploy/site.env` when the key is absent from both
  files (cosmetic)
### Not reviewed
- `make check` / `make check-task` themselves (gates; check-task runs on main after land)
- `make test` (full C# suite) and `make test-client` locally — slow suites `make check-task` runs after
  land; the only C# file in the diff is `SyncScheduleTests.cs` (16/16 run here), no SPA file changed
- the first real GitHub Actions run (the owner's check after the first push, per the brief, for the report)

## Round 2 — 5c9b553d (NEW ROUND after make land)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-proved the rebase instead of the code: `git range-diff` of the four old commits against the
rebased ones showed all four `=` (no hunk lost or altered), main's 0fa666df..5c9b553d delta (48 files, +1329/-41,
all M4.46) touches zero of the task's files (deploy, Makefile, .github, the site test files, SyncScheduleTests), and
I re-applied the brief's two named mutations at the new HEAD — a non-example registry in `deploy/site.env` and an
`upload-artifact` step in `ci.yml` — expecting the same reds as round 1; `test_manifests` and `test_ci` each failed by
exactly 1. The full SPA suite failed 347 in the scratch worktree, but the error
(`Cannot read properties of null (reading 'useEffect')`, react resolved through the node_modules symlink) is a harness
artifact: the task diff carries zero SPA files, so the lane's SPA tree is byte-identical to main's, and main passes
1264/1264 with the wire-contract and client files (117) green in both trees.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `git range-diff 0fa666df~4..0fa666df 10e022c..5c9b553d`; delta file list | Done-when 11 (rebase integrity) | caught: all 4 commits `=`, no hunk lost; 0fa666df..5c9b553d touches 0 task files; 93fe1ea..10e022c empty under deploy/Makefile/.github |
| E2 | site.env REGISTRY -> registry.private.test (round 1 E1) | Done-when 9 (a), fix: deploy/site.env:12 | caught: test_manifests 1/138 red at 5c9b553d |
| E3 | ci.yml + upload-artifact step (round 1 E9) | Done-when 9 (b), fix: .github/workflows/ci.yml:32 | caught: test_ci 1/5 red at 5c9b553d |
| E4 | test_manifests + test_ci unmutated at 5c9b553d | Done-when 9, 11 | caught: 138 OK + 5 OK, matching the claim |
| E5 | vitest wireContract+client in the worktree; full suite worktree vs main | Done-when 11 (test-client) | caught: 117 green in the worktree; main (SPA byte-identical, 0 SPA files in diff) 1264/1264; worktree 347 failures are the symlink dual-React artifact, not the code |
| E6 | poc_parity grep, `grep -c parity Makefile`, site file list, SECURITY/CONTRIBUTING/README links, no site.local.env | Done-when 1, 3, 4, 5, 6, 7 | caught: all hold at the new HEAD (rc 1, 0, one site file, both docs present, 2 README links) |
### Findings
none
### Outside the change
none
### Done-when
- (`M5.30`) neutral `site.env` + `cp` header, `site.example.env` retired — met:
  `grep -cE '^AUTONOMICS_REGISTRY=.*\.example$'` -> 1; `git ls-files deploy/` shows only `site.env` +
  `scripts/site.sh`; E2 kills the neutral-value test
- (`M5.30`) override wiring (`.gitignore`, Makefile `-include`, `site.sh`, `kustomize/prod-local`, skaffold,
  `deploy.sh`, Amendments 1-2) — met: carried — range-diff `=` proves every mutated file is content-identical to
  the ones round 1 E2-E8/E10 caught; main's delta touches 0 of them
- (`M5.30`) docs explain the override, no stale example instructions — met: DEPLOY/LOCAL-DEV/SECRETS/README unchanged
  since round 1 (0 in delta); round 1 read the diffs
- (`M5.32`) parity tooling removed — met: `git grep -n poc_parity` with the two exclusions rc 1;
  `grep -c parity Makefile` -> 0
- (`M5.33`) `SECURITY.md`, `CONTRIBUTING.md`, README links — met: all present and unchanged since round 1's read;
  README grep -> 2 links
- (`M5.34`) read-only `ci.yml` — met: read at 5c9b553d: push + pull_request, `ubuntu-latest`,
  `permissions: contents: read`, no secrets/publish/upload/docker, `global.json`, Node 22, Python 3.12, the five
  make targets; E3 kills
- red-first tests — met: round 1 E11 (red at BASE, green at HEAD); 138 + 5 green at 5c9b553d (E4), E2/E3 red
- falsifier experiments (a)(b)(c) — met: (a) E2, (b) E3 re-applied this round; (c) round 1 E10,
  kustomize files unchanged (range-diff `=`); no `site.local.env` in tree or repo
- `make check` + `check-task`, suites proven — met: `make check` green per claim at 5c9b553d (not re-run); test-client
  1264/1264 via main (E5). pending: `make check-task` (on main after land) and the report
### Observations
- the scratch worktree's `node_modules` symlink produces a dual-React resolution artifact under the full vitest run
  (component tests only; api/wire-contract files pass in both trees) — run SPA suites from a checkout with a real
  install; harness note, not code
### Not reviewed
- `make check-task` (never run in a lane; runs on main after land) and the full C# suite: `SyncScheduleTests.cs` is
  content-identical since round 1 (16/16 there), and main's delta adds no SyncSchedule file

## Round 3 — 9bfccd2f (end-task coverage refusal on the carried lane-rule diff)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I proved the one branch line the end-task coverage gate said no round had mutated. The 9bfccd2
docstring reflow made `tools/arg.py:1563` — the line carrying the DECISIONS #67 rule "An implicitly shared file
clashes only when both name it" — a line the 97ad0ea..HEAD diff adds, and rounds 1-2 never touched this file (the
brief's Scope does not name tools/arg.py; their experiments were deploy, ci and kustomize). In the scratch worktree
I restored the pre-59736b1 one-sided shared refusal on top of HEAD (re-added the shared-list tail, kept the visual
and wire-mirror lines) and ran the full tools suite: 3 of 191 red, exactly the rule's tests — starting M0.5 refused
with Makefile, api/types.ts and wireContract.json each "(implicitly shared)", the DTO clash's refusal now naming
types.ts, and the second mirror lane refused at start. Restoring, I dropped `or visual` from the allowed disjunction:
the visual-folder note test went red while the same-file guard and the land-side visual test stayed green. Unmutated,
all 191 pass.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | restored the pre-59736b1 one-sided shared refusal in scope_clash: re-added the shared-list tail (a shared token from either side, via is_shared, appended to hard before the return), kept HEAD's visual/wire-mirror lines; ran the full tools suite | fix: tools/arg.py:1563 | caught: 3 of 191 red — LaneStartTest.test_a_shared_file_clashes_only_when_both_name_it_and_wire_mirrors_are_a_note (start M0.5 refused: Makefile, api/types.ts, wireContract.json each "(implicitly shared)" — the #67 symptom), LaneStartTest.test_one_dto_named_by_both_still_clashes_beside_the_mirrors (the refusal now names types.ts), LandTest.test_two_lanes_on_the_wire_mirrors_start_and_the_second_land_is_a_new_round (second start refused); test_force_starts_beside_a_shared_file_or_a_path_overlap_and_records_the_reason stays green — both sides name the Makefile, so the one-sided rule is inert there |
| E2 | dropped `or visual` from scope_clash's allowed disjunction (kept the is_soft and is_wire_mirror terms); ran the three visual tests | fix: tools/arg.py:1572 | caught: LaneStartTest.test_a_whole_visual_folder_is_a_note_beside_other_visual_tokens red (a second unit on the visual/ folder token refused as a hard overlap); test_one_visual_file_named_by_both_still_clashes green (a same-file pair is hard either way), test_main_changing_a_visual_fixture_is_a_new_round_for_a_lane_naming_the_folder green (the land-side rule reads scope_clash_paths, not this line) |
| E3 | full tools suite (test_arg.py via discover) unmutated in the scratch worktree, both mutations restored, git status clean | Done-when 11 (suite proven at HEAD) | caught: Ran 191 tests, OK, exit 0 (96 s) |
### Findings
none
### Outside the change
none
### Done-when
- All ten brief items (M5.30-M5.34, red-first tests, falsifier experiments (a)-(c), suites proven) — met: rounds 1-2;
  the four M5.30 commits on HEAD are content-identical to round 2's (range-diff all `=`); this round adds the
  coverage line E1/E2 over the lane-rule diff rounds 1-2 never read
- `make check` + `make check-task` green — met: check-task ran on main after land:
  docs/features/runs/M5.30/check-task.log ends "check: GREEN", command exited 0; no C#/SPA file of this task
  changed since round 1 (SyncScheduleTests.cs 16/16 there)
- report — pending: the implementer finalizes docs/features/reports/M5.30.md and runs the stamp; end-task
  reads both after this round
### Observations
none
### Not reviewed
- the report's content (the implementer finalizes it after the stamp)
- the C#/SPA suites and check-task itself: check-task GREEN on main after land; the M4.69 files inside
  5c9b553d..9bfccd2f belong to M4.69, and M5.30's own four commits are unchanged (range-diff `=`)
- the first real GitHub Actions run (the owner's check after the first push)
