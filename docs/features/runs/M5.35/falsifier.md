# M5.35 — falsifier

## Round 1 — 8e46134f (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I removed `or path.startswith(check.BASELINES)` at `tools/public_export.py:213`; I expected
`test_plan_lists_images_and_hides_rule_values` to go red; it stayed green (`RC=0`) because both `docs/shot.png` and
`base.png` use identical `make_png()` bytes and `seen_blobs` deduplicated `base.png` before the baseline filter ran.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Dropped `--replace-message` at `tools/public_export.py:527` | Done-when (d), fix: `tools/public_export.py:527` | caught: `test_d_commit_message_rewritten` failed (rc=1, 2 masked commit-message findings) |
| E2 | Removed `dropped/` from `drop_paths` in `tools/tests/test_public_export.py:93` | Done-when (a), (f) | caught: `test_a` failed (`dropped/inside.txt` present) and `test_f` failed (`dropped-path` missing) |
| E3 | Removed sorting of `literals` at `tools/public_export.py:130` | Done-when (e), fix: `tools/public_export.py:130` | caught: `test_e_export_is_deterministic_and_rules_sorted` failed (unsorted lengths) |
| E4 | Removed `is_binary(src_data)` skip at `tools/public_export.py:452` | Done-when (g), fix: `tools/public_export.py:452` | caught: `test_g_binary_blob_left_byte_identical` failed (`head-diff blob.bin`) |
| E5 | Replaced `if is_binary(data):` with `if False:` at `tools/public_export.py:471` | Done-when (g), fix: `tools/public_export.py:471` | caught: `test_g_binary_blob_left_byte_identical` failed (2 masked `site-value` findings on `blob.bin`) |
| E6 | Replaced `if check_head:` with `if False:` at `tools/public_export.py:479` | Done-when (i), fix: `tools/public_export.py:479` | caught: `test_i_verify_source_checks_head_parity` failed (`0 != 1`) |
| E7 | Replaced PNG scan guard with `if False:` at `tools/public_export.py:469` | Done-when (j), fix: `tools/public_export.py:469` | caught: `test_j_verify_checks_png_text_chunks` failed all 4 subtests (`t.png`, `z.png`, `i.png`, `e.png`) |
| E8 | Reverted `TemporaryFile` to `subprocess.PIPE` at `tools/public_export.py:248-251` | fix: `tools/public_export.py:248-251` | caught: `test_read_objects_batch_large_stdin_no_deadlock` failed (`TimeoutExpired` at 10s) |
| E9 | Disabled host-rule check at `tools/public_export.py:98` | Done-when (b), fix: `tools/public_export.py:98` | caught: both `test_b_replacements_and_rename_words` and `test_b_site_value_beats_rename_word` failed |
| E10 | Replaced arrow/newline check with `if False:` at `tools/public_export.py:154` | fix: `tools/public_export.py:154` | caught: `test_arrow_in_rule_value_exits_2_without_leaking_value` failed (`0 != 2`) |
| E11 | Dropped trailing-slash branch in `is_dropped` at `tools/public_export.py:176-179` | Done-when (a), fix: `tools/public_export.py:176-179` | caught: `test_a` failed (`dropped-path` and `head-extra` on `dropped-notes.md`) |
| E12 | Added early `return []` at `tools/public_export.py:111` | Done-when (b), fix: `tools/public_export.py:111` | caught: `test_b_replacements_and_rename_words` failed (words unrenamed) |
| E13 | Replaced email domain check with `if True:` at `tools/public_export.py:347` | Done-when (f), fix: `tools/public_export.py:347` | caught: `test_f_verify_allows_configured_email_domains` failed (2 masked `email` findings) |
| E14 | Replaced JSON GPS check with `if False` at `tools/public_export.py:476` | Done-when (f), fix: `tools/public_export.py:476` | caught: `test_f_verify_catches_all_findings_and_masks_values` failed (`gps` missing) |
| E15 | Removed `or path.startswith(check.BASELINES)` at `tools/public_export.py:213` | fix: `tools/public_export.py:213` | escaped: `test_plan_lists_images_and_hides_rule_values` passed (`RC=0`) because both PNGs share one blob SHA |
### Findings
1. `test_plan_lists_images_and_hides_rule_values` cannot detect a broken visual-baseline exclusion because
   `docs/shot.png` and `base.png` use identical `make_png()` bytes, so `seen_blobs` deduplicates `base.png` first —
   `edit tools/public_export.py:213 to remove or path.startswith(check.BASELINES)` then run
   `PYTHONPATH=tools:tools/tests .venv/bin/python -m unittest`
   `test_public_export.PublicExportTest.test_plan_lists_images_and_hides_rule_values`
   (exits 0) — smallest fix: give `base.png` distinct bytes (e.g. `make_png([(b"tEXt", b"k\\x00baseline")])`).
### Outside the change
none
### Done-when
- Unit tests (a)-(j), plan, arrow rule, missing filter-repo, large-stdin deadlock — met: 16 tests OK in 7.649s in
  scratch worktree (note Finding 1 weakens the baseline-exclusion assertion in
  `test_plan_lists_images_and_hides_rule_values`)
- Rehearsal stats and `--source` verify — met: read-only check on `/private/tmp/autonomics/public-export/rehearsal`
  shows HEAD `3102a460` (matches `f2bb9cf5` subject), 3406 commits, 0 merges, 1 author, 0 remotes,
  `in-pack: 27217`, `packs: 1`, `size-pack: 162.84 MiB`, `.git` `164M`, `tools/public_export.yaml` rewritten to
  `prodserver: prodserver`; `make public-export-plan` reports 5 drop paths (all verified gone at HEAD), 3 strip blobs,
  13 replacement rules, 3423 commits on main (3419 at `f2bb9cf5` + 4 inert commits), 12 dropped-only commits,
  20 images outside visual baselines; `gitleaks` step pending owner publish check
- Rehearsal test runs (`make bootstrap`, `make build`, `make test-py`, `make test-client`, `make test`) — met:
  reported green by implementer (`test-py` 813, `test-client` 1334, `test` 2437; not re-run by falsifier)
- `docs/infra/PUBLIC-EXPORT.md` updated with `make public-export`, private CI dry run, later releases, no manual
  filter-repo block — met: inspected in full
- Amendment 2 code name `prodserver` and host-name removal from code/scripts/goldens — met:
  `git grep -n -w -i prodserver -- . ':!*.md' ':!docs/features/registry.yaml' ':!tools/public_export.yaml'` exited 1;
  `test_compose.py` (39 OK), `test_manifests.py` (139 OK), `test_arg.py -k Golden` (24 OK)
- Falsifier experiments (drop `--replace-message`, drop `drop_paths`, unsorted literals, binary skip, HEAD check,
  PNG chunk reader) — met: E1, E2, E3, E4, E5, E6, E7 all caught
- `make check-task` and report — pending: runs after falsifier GO
### Observations
- `read_objects_batch` (`tools/public_export.py:251`) emits `ResourceWarning: unclosed file` on `proc.stdout` during
  tests because the pipe is not closed in a `finally:` block, and `proc.returncode` is not checked after `proc.wait()`.
- Commit count delta on rehearsal (`3419 - 3406 = 13` vs 12 `dropped-only commits` in `plan`): `plan` counts only
  `drop_paths`-only commits, while `strip_blobs` also touches an early sample commit (`04bbf48`).
- `test_no_compose_file_names_the_private_registry_image` (`tools/tests/test_compose.py:420`) asserts against the
  tracked placeholder `registry.example` in `deploy/site.env`, matching Amendment 2's example; real private registry
  names are guarded by `resources/redact.json` in `make check`.
- HEAD reviewed is `8e46134f`: two inert brief commits (`87bc640`, `8e46134`) landed on `main` after `9890fad0`.
### Not reviewed
- At the 40-tool-call cap, the remaining branch lines of `tools/public_export.py` were not individually mutated
  (including defensive guards and error paths such as `39`, `47`, `65`, `68`, `76`, `79`, `82`, `95`, `101`, `103`,
  `115`, `128`, `187`, `195`, `207`, `210`, `216`, `219`, `221`, `231`, `238`, `245`, `254`, `257`, `274-281`, `294`,
  `298`, `302`, `305`, `312`, `320`, `343`, `350`, `354`, `358`, `366`, `370`, `387`, `389`, `392`, `396`, `410`,
  `423`, `427`, `453`, `460`, `511`, `516`, `518`, `528`, `532`, `538`, `541`, `586`, `589`, `591`, `594`, `599`),
  plus docstring lines `74`, `169`, `174` matched by the branch regex.
- Did not re-run `make bootstrap`/`build`/`test*` inside `/private/tmp/autonomics/public-export/rehearsal`.

## Round 2 — 93b5aba8 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E15 (removed `or path.startswith(check.BASELINES)` at `tools/public_export.py:213`) at
`93b5aba8`; I expected `test_plan_lists_images_and_hides_rule_values` to fail now that `base.png` has distinct bytes; it
failed (`MUTATED_RC=1`, `base.png` appeared in `plan` output).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E16 | Re-applied E15 at `tools/public_export.py:213` | fix: `tools/public_export.py:213` | caught: `test_plan_lists_images_and_hides_rule_values` failed (`base.png` in output) |
| E17 | Disabled `redact.json` guard at `tools/public_export.py:76` | fix: `tools/public_export.py:76` | caught: `test_h_missing_inputs_and_nonempty_target` failed (`0 != 2`) |
| E18 | Disabled home rule at `tools/public_export.py:128` | fix: `tools/public_export.py:128` | caught: `test_b_replacements_and_rename_words` failed (`home-path`) |
| E19 | Disabled `eXIf` match at `tools/public_export.py:320` | fix: `tools/public_export.py:320` | caught: `test_j_verify_checks_png_text_chunks` failed (`e.png`) |
| E20 | Disabled `head-diff` at `tools/public_export.py:453` | fix: `tools/public_export.py:453` | caught: `test_i_verify_source_checks_head_parity` failed (`0 != 1`) |
| E21 | Disabled `filter_repo is None` guard at `tools/public_export.py:516` | fix: `tools/public_export.py:516` | caught: `test_missing_filter_repo_exits_2` errored (`TypeError`) |
| E22 | Disabled `strip_blobs` flag at `tools/public_export.py:532` | fix: `tools/public_export.py:532` | caught: `test_c_strip_blob_keeps_later_revision` failed (`strip-blob`) |
| E23 | Disabled `site.local.env` guard at `tools/public_export.py:82` | fix: `tools/public_export.py:82` | caught: `test_h` errored (`FileNotFoundError`) |
| E24 | Disabled `ALLOWED_HOMES` check at `tools/public_export.py:343` | fix: `tools/public_export.py:343` | caught: `test_f` failed (`home-path` missing) |
| E25 | Disabled `old in text` check at `tools/public_export.py:350` | fix: `tools/public_export.py:350` | caught: `test_j` failed (`z.png`) |
| E26 | Disabled `redact` match at `tools/public_export.py:354` | fix: `tools/public_export.py:354` | caught: `test_j` failed (`t.png`, `e.png`) |
| E27 | Disabled `rename-word` match at `tools/public_export.py:358` | fix: `tools/public_export.py:358` | caught: `scan_text_identifiers("hello prodserver", spec)` returned `[]` |
| E28 | Disabled `has_exif` branch at `tools/public_export.py:370` | fix: `tools/public_export.py:370` | caught: `test_j` failed (`e.png`) |
| E29 | Disabled `drop_paths` flag at `tools/public_export.py:528` | fix: `tools/public_export.py:528` | caught: `test_a` failed (`dropped/inside.txt`, `old/drop.txt`) |
| E30 | Disabled empty/same filter at `tools/public_export.py:95` | fix: `tools/public_export.py:95` | caught: probe emitted `('onlylocal', None), ('same', 'same'), ('', '')` |
| E31 | Disabled sibling binary check at `tools/public_export.py:195` | fix: `tools/public_export.py:195` | caught: `find_filter_repo()` returned `None` |
| E32 | Disabled `seen_blobs` check at `tools/public_export.py:219` | fix: `tools/public_export.py:219` | caught: `test_plan_lists_images_and_hides_rule_values` failed (`0` images) |
| E33 | Forced `if True: break` at `tools/public_export.py:254` | fix: `tools/public_export.py:254` | caught: `test_read_objects_batch_large_stdin_no_deadlock` timed out |
| E34 | Disabled dropped-only tally at `tools/public_export.py:275` | fix: `tools/public_export.py:275` | caught: `test_plan_lists_images_and_hides_rule_values` showed `0` |
| E35 | Disabled `check_rc` raise at `tools/public_export.py:39` | fix: `tools/public_export.py:39` | caught: `run_git` returned rc `128` instead of raising |
| E36 | Disabled config file check at `tools/public_export.py:47` | fix: `tools/public_export.py:47` | caught: raised `FileNotFoundError` instead of `ExportError` |
| E37 | Disabled comment/blank skip at `tools/public_export.py:65` | fix: `tools/public_export.py:65` | caught: `parse_env_file` raised `ValueError` |
| E38 | Disabled `site.env` guard at `tools/public_export.py:79` | fix: `tools/public_export.py:79` | caught: `require_inputs` fell through to `site.local.env` error |
| E39 | Disabled `tracked_hosts` check at `tools/public_export.py:101` | fix: `tools/public_export.py:101` | caught: `site_literal_pairs` skipped host extraction |
| E40 | Forced `AUTONOMICS_` check true at `tools/public_export.py:68` | fix: `tools/public_export.py:68` | caught: `parse_env_file` included `FOO` |
| E41 | Disabled `host not in tracked_hosts` at `tools/public_export.py:103` | fix: `tools/public_export.py:103` | caught: `site_literal_pairs` omitted host pair |
| E42 | Disabled no-op rename skip at `tools/public_export.py:115` | fix: `tools/public_export.py:115` | caught: `rename_word_rules` returned 3 rules for same-word map |
| E43 | Disabled `length <= 2` branch at `tools/public_export.py:187` | fix: `tools/public_export.py:187` | caught: `mask_match("ab")` leaked `a***b (len 2)` |
| E44 | Disabled size line check at `tools/public_export.py:238` | fix: `tools/public_export.py:238` | caught: `batch_object_sizes` returned `{}` |
| E45 | Disabled empty `shas` guard at `tools/public_export.py:245` | fix: `tools/public_export.py:245` | caught: `read_objects_batch(".", [])` raised `IndexError` |
| E46 | Disabled missing-object skip at `tools/public_export.py:257` | fix: `tools/public_export.py:257` | caught: `read_objects_batch` raised `IndexError` |
| E47 | Disabled empty guard at `tools/public_export.py:231` | fix: `tools/public_export.py:231` | equivalent: empty stdin yields empty output and returns `{}` |
| E48 | Disabled empty `seen_blobs` guard at `tools/public_export.py:221` | fix: `tools/public_export.py:221` | equivalent: empty `seen_blobs` yields `rows = []` via `231` |
| E49 | Disabled raw commit/header guards at `tools/public_export.py:207-210` | fix: `tools/public_export.py:207-210` | equivalent: non-matching lines are filtered by `213`/`216` |
| E50 | Disabled `len(parts) < 5` guard at `tools/public_export.py:216` | fix: `tools/public_export.py:216` | equivalent: `git log --raw` emits 5+ fields for valid entries |
| E70 | Disabled tally checks at `tools/public_export.py:274-279` | fix: `tools/public_export.py:274-279` | caught: `count_dropped_only_commits` returned `(0, 0)` |
| E71 | Disabled trailing tally check at `tools/public_export.py:281` | fix: `tools/public_export.py:281` | caught: `count_dropped_only_commits` returned `(0, 0)` |
| E52 | Disabled blob scan guards at `tools/public_export.py:294-298` | fix: `tools/public_export.py:294-298` | caught: `collect_commit_blobs` raised `ValueError` |
| E53 | Disabled blob filters at `tools/public_export.py:302-305` | fix: `tools/public_export.py:302-305` | equivalent: repos without submodules have no `160000` mode |
| E54 | Disabled PNG signature check at `tools/public_export.py:312` | fix: `tools/public_export.py:312` | equivalent: `png_exif_bytes(b"not-a-png")` still returns `[]` |
| E55 | Disabled `chunks is None` guard at `tools/public_export.py:366` | fix: `tools/public_export.py:366` | caught: `scan_png` raised `TypeError` on non-PNG |
| E56 | Disabled history scan guards at `tools/public_export.py:387-392` | fix: `tools/public_export.py:387-392` | caught: `scan_history_structure` returned `[]` |
| E57 | Disabled author count check at `tools/public_export.py:396` | fix: `tools/public_export.py:396` | caught: `scan_history_structure` omitted `author` finding |
| E58 | Disabled record guard at `tools/public_export.py:410` | fix: `tools/public_export.py:410` | caught: `scan_commit_messages` raised `ValueError` |
| E59 | Disabled empty entry guard at `tools/public_export.py:423` | fix: `tools/public_export.py:423` | caught: `list_tree_blobs` raised `ValueError` |
| E60 | Disabled submodule skip at `tools/public_export.py:427` | fix: `tools/public_export.py:427` | equivalent: no `160000` submodule entries exist in this repo |
| E61 | Disabled `.git` dir check at `tools/public_export.py:460` | fix: `tools/public_export.py:460` | caught: `verify_repo` skipped non-repo check to `redact.json` |
| E62 | Disabled non-empty target check at `tools/public_export.py:511` | fix: `tools/public_export.py:511` | caught: `test_h` failed (`non-empty` error message missing) |
| E63 | Disabled `--show-rules` print at `tools/public_export.py:518` | fix: `tools/public_export.py:518` | caught: probe stdout omitted `literal:` line |
| E64 | Disabled filter-repo rc check at `tools/public_export.py:538` | fix: `tools/public_export.py:538` | caught: probe returned `0` with `/usr/bin/false` |
| E65 | Disabled `origin` remove check at `tools/public_export.py:541` | fix: `tools/public_export.py:541` | equivalent: `git-filter-repo` already removes `origin` |
| E66 | Checked `--help` exit at `tools/public_export.py:586` | fix: `tools/public_export.py:586` | equivalent: `main(["--help"])` returns `0` via `SystemExit` |
| E67 | Disabled `plan`/`export` dispatch at `tools/public_export.py:589-591` | fix: `tools/public_export.py:589-591` | caught: `test_h` errored (`AttributeError: dir` in `cmd_verify`) |
| E68 | Re-raised `ExportError` at `tools/public_export.py:594` | fix: `tools/public_export.py:594` | caught: `main` raised `ExportError` instead of returning `2` |
| E69 | Read `tools/public_export.py:599` | fix: `tools/public_export.py:599` | equivalent: standard `if __name__ == "__main__":` guard |
| E72 | Read docstring `tools/public_export.py:74` | fix: `tools/public_export.py:74` | equivalent: docstring matched by branch regex, no branch logic |
| E73 | Read docstring `tools/public_export.py:169` | fix: `tools/public_export.py:169` | equivalent: docstring matched by branch regex, no branch logic |
| E74 | Read docstring `tools/public_export.py:174` | fix: `tools/public_export.py:174` | equivalent: docstring matched by branch regex, no branch logic |
### Findings
none
### Outside the change
none
### Done-when
- Unit tests (a)-(j), plan, arrow rule, missing filter-repo, large-stdin deadlock — met: 16 tests OK in 7.488s at
  `93b5aba8`; E16 confirms `test_plan_lists_images_and_hides_rule_values` now catches a broken baseline filter
- Rehearsal stats and `--source` verify — met: unchanged from Round 1 (read-only verified on
  `/private/tmp/autonomics/public-export/rehearsal`; code unchanged since `f2bb9cf5` except `test_public_export.py`)
- Rehearsal test runs (`make bootstrap`, `make build`, `make test-py`, `make test-client`, `make test`) — met:
  reported green by implementer (`test-py` 813, `test-client` 1334, `test` 2437; not re-run by falsifier)
- `docs/infra/PUBLIC-EXPORT.md` — met: unchanged from Round 1
- Amendment 2 code name `prodserver` and host-name removal — met: unchanged from Round 1
- Falsifier experiments — met: E1-E14, E16-E68 caught or equivalent; Finding 1 resolved
- `make check-task` and report — pending: runs after falsifier GO
### Observations
- Round 1 observations stand (`ResourceWarning` on `read_objects_batch`, `04bbf48` stripped commit accounting for
  `3419 - 3406 = 13`, and `test_compose.py` checking `registry.example` per Amendment 2).
### Not reviewed
- Did not re-run `make bootstrap`/`build`/`test*` inside `/private/tmp/autonomics/public-export/rehearsal`.
