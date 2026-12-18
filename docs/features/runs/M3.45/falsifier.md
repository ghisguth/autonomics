# M3.45 — falsifier

## Round 1 — 510a4a8d (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated each changed branch in `tools/check.py` inside the scratch worktree and ran
`VisualBaselinesTest`; I expected each mutation to fail the matching test, and E1–E9 all failed in the right way.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `if branch == "HEAD":` scratch-worktree block (`tools/check.py:2409-2411`) | fix: tools/check.py:2409 | caught: `test_detached_scratch_worktree_scopes_to_own_unit` and `test_unrelated_detached_worktree_resolves_no_task` failed (resolved all 4 in-progress tasks) |
| E2 | Reverted `lane/` branch in `started_task_ids` to `[branch[len("lane/"):]]` (`tools/check.py:2404-2405`) | fix: tools/check.py:2404 | caught: `test_lane_expands_fix_group_ids` failed (`['M1.1'] != ['M1.1', 'M1.2']`) |
| E3 | Dropped `unit_start_commit(ctx.repo, ids, ctx.base)` in `check_visual_baselines` (`tools/check.py:2424`) | Done-when 3 | caught: `test_relanded_fix_group_allows_pngs_changed_since_start` and `test_relanded_fix_group_still_rejects_never_changed_png` failed on `runs-mobile-light.png` |
| E4 | Dropped `listed_base` in `check_report` (`tools/check.py:3496`) | fix: tools/check.py:3496 | caught: `test_check_report_allows_pngs_changed_since_group_start` failed on `runs-mobile-light.png` |
| E5 | Widened `changed` to `_baseline_pngs(repo, listed_base or base)` (`tools/check.py:2288-2290`) | fix: tools/check.py:2288 | caught: `test_relanded_fix_group_still_requires_pngs_changed_since_base` failed (also required `runs-mobile-light.png`) |
| E6 | Dropped `if text != subject: continue` in `unit_start_commit` (`tools/check.py:2308`) | fix: tools/check.py:2308 | caught: `test_unit_start_commit_requires_exact_subject_and_ancestor` failed (accepted `Revert "task(M1.1,M1.2): started"`) |
| E7 | Dropped `merge-base --is-ancestor` check in `unit_start_commit` (`tools/check.py:2310`) | fix: tools/check.py:2310 | caught: `test_unit_start_commit_requires_exact_subject_and_ancestor` failed (accepted commit after `early_base`) |
| E8 | Replaced `if row.get("id") == task_id:` with `if False:` in `_group_ids` (`tools/check.py:2395`) | fix: tools/check.py:2395 | caught: `test_lane_expands_fix_group_ids` failed (`['M1.1'] != ['M1.1', 'M1.2']`) |
| E9 | Replaced `if _baseline_pngs(ctx.repo, ctx.base):` with `if False:` (`tools/check.py:2425`) | fix: tools/check.py:2425 | caught: `test_without_a_report_it_is_only_a_note` failed (`([], []) != ([], ['visual-baselines'])`) |
| E10 | Probed edge cases (`SCRATCH_WORKTREE`, `undo-`, group expansion in scratch tree, body-only mention, `base=None`, empty `ids`, no-baseline land 2, `listed_base == base`) | bug class: tools/check.py:2302 | equivalent: `if not ids:` guards an empty `task(): started` lookup; all 8 edge-case probes passed (`ALL EDGE-CASE PROBES OK`) |
| E11 | Docstring lines matched by `branch_lines` (`tools/check.py:2301`, `tools/check.py:2392`) | fix: tools/check.py:2301 | equivalent: docstrings contain prose words `or` / `when` and are not executable branches |
| E12 | Docstring line matched by `branch_lines` (`tools/check.py:2392`) | fix: tools/check.py:2392 | equivalent: docstring prose only, not an executable branch |
### Findings
none
### Outside the change
none
### Done-when
- Detached worktree never falls back to all in-progress tasks; scratch worktrees scope to own unit (group-expanded) and
  others return `[]` — met: E1 red on both detached tests; probe passed for `falsify-`, `undo-`, group expansion, and
  non-matching suffixes.
- `lane/<ID>` expands registry `group` field — met: E2 and E8 red on `test_lane_expands_fix_group_ids`; 20/20
  `VisualBaselinesTest` OK.
- `[item 2]` `baseline_findings` accepts `listed_base=None` and both callers pass `unit_start_commit(repo, ids, base)`
  — met: E3–E7 red when mutated; probe confirmed land-2-no-baseline and `listed_base == base`.
- Never-changed PNG still fails `visual-baselines` with `"did not change since BASE"` — met:
  `test_relanded_fix_group_still_rejects_never_changed_png` and `test_detached_scratch_worktree_checks_own_report` OK in
  `VisualBaselinesTest` (20 tests, 2.753s).
- Red first on base — met: 6 of 8 brief tests + 9th helper test fail at base; 2 `# passes-at-base:` guard tests protect
  kept behaviour (E5 proves `test_relanded_fix_group_still_requires_pngs_changed_since_base` catches widening
  `changed`).
- Falsifier experiments (1)–(3) — met: (1) E1, (2) E3/E4, (3) E5 caught by
  `test_relanded_fix_group_still_requires_pngs_changed_since_base`.
- `make check` then `make check-task` green — pending: `make check-task` runs on main after `make land`.
### Observations
- Brief experiment (3) wording named `test_listed_but_unchanged_png_fails` and
  `test_relanded_fix_group_still_rejects_never_changed_png`, whereas widening `changed` actually turns
  `test_relanded_fix_group_still_requires_pngs_changed_since_base` red, since never-changed PNGs did not change since
  `listed_base` either.
- Lane base is `f2d7c988` (brief was written against `6d27212`).
- `tools/check.py` cites `tools/arg.py:1776` for `SCRATCH_PREFIXES`, which matches the current line accurately.
### Not reviewed
- Full `tools/tests` suite (796 tests) was not re-run in this round; ran `VisualBaselinesTest` (20 tests) and
  `test_arg.py -k test_end_refuses_an_unmarked_commit_outside_the_scope_and_names_both_fixes` (1 test).
