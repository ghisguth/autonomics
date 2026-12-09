# M0.4 — falsifier

## Round 1 — 898db4e (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** I applied 10 mutations of my own to `tools/data_archive.py` in the falsify worktree, chosen to be
different from the implementer's 15. They were: an unknown differing destination file is not a conflict; the manifest
check runs before the equality check; FORCE skips the dirty-tree check; refusal comes after planning but without the
force guard; the missing-in-source count counts every data file; git status over the whole repository; no symlink
conflict at the destination; non-atomic copy; the profile regex matches at any depth; the FitIndex regex matches any
name. I expected each of the first five to turn a test red, and each did. The last five survived, which gives the test
gaps listed under Observations; the production code is right on all five. Next I ran a behaviour probe with temp dirs:
data/ holds `{"x": true}` and the committed destination holds `{"x": 1}`. Export reported it "unchanged (identical or
equal JSON)", exit 0, and did not copy the file. This is the defect in finding 1.

### Findings
1. `same_content` compares parsed JSON with Python `==`, where `True == 1` and `1 == 1.0`. As a result, a JSON file
   whose content really differs (`true` vs `1`) is skipped as "equal JSON". The export never writes it and the manifest
   is moved to the destination's sha. The user's change is dropped without a message, although D1 says only equal
   parsed content is skipped. To reproduce, import `{"x": true}` as `garmin/metrics/sleep/2026-01-01.json` into a temp
   `data/`, commit `{"x": 1}` at that path in a temp git destination, then run
   `tools/data_archive.py export --to <dest> --data <data>`. It exits 0 with "unchanged ... 1" and the destination stays
   `{"x": 1}`. Smallest fix: compare with a type-strict recursive equality (bool, int, float, str, list and dict must
   match by type as well as value) and add a test with `true` vs `1`, which is red today.

### Done-when
- import copies only source kinds and prints counts per kind: met. `test_copies_only_source_kinds` and
  `test_counts_per_kind` pass. A read-only dry run of the real archive into a temp `--data` printed 63887 source files:
  60896 daily, 3 profiles, 1493 meta, 1493 zips, 2 FitIndex, 2803 skipped, exit 0, no file names, nothing created. The
  daily count equals the seeder-style count of `metrics/<endpoint>/*.json` (60896; 0 non-date JSON files; 0 symlinks).
- non-empty refusal ignoring `.DS_Store`, and DRY_RUN writes nothing: met. Tests pass.
  `make data-import DRY_RUN=1 FROM=<tmp>` printed the table and created no `data/` in the repo.
- export is the inverse, never touches tokens or non-source files, refuses conflicts (D1-D2), DRY_RUN writes nothing:
  met by the tests, and my mutations M1, M4, M6 and M7 went red. The one exception is finding 1 (the D1 equality is too
  loose).
- FROM/TO missing or not a directory gives one `error:` line and exit 2: met. `make data-import` without FROM printed
  `error: FROM is missing (...)`, exit 2. `make data-export` without a data/ printed `error: --data is not a directory`,
  exit 2.
- test file: met. It has 28 tests, all pass at HEAD. The module is absent at BASE, so they fail there. In the main tree,
  `python -m unittest discover -s tools/tests` is OK.
- DATA.md states the FORCE and export-conflict rules: met (the diff to `docs/infra/DATA.md`).
- Tests added by the decisions (manifest conflict + FORCE, dirty refusal, missing count, JSON equality skip) and
  DATA-MODEL.md:53 neutral name: met.
- `make check` then `make check-task`: not run by me (the implementer runs them after the stamp). The claim says
  `make check` is red only because of the untracked `docs/features/briefs/M1.1.md`, which is outside this task.
- Decision choice: an existing destination file that differs and is absent from the manifest is a conflict. I accept
  it. D2 only exempts "absent from the manifest and absent at the destination", and a conflict here is the reading that
  never clobbers a file, which the Goal asks for. DATA.md states it.

### Observations
- These test gaps survived mutation. The production code is correct in each case, so none of them blocks:
  - git status limited to `-- .`: nothing tests that changes elsewhere in the destination repository do not refuse.
  - a symlink at the destination is a conflict: untested.
  - the profile regex at any depth would turn `metrics/<endpoint>/foo.json` into a profile: no fixture has a non-date
    JSON in an endpoint dir.
  - a FitIndex pattern that matches any name would copy `fitindex/.DS_Store`: no fixture has a non-CSV file in
    `fitindex/`.
- `data-import` and `data-export` do not take the `DATA_LOCK` that the other data targets use. The brief does not ask
  for it.
- `$(if $(FORCE),--force)` treats `FORCE=0` as set. This is the same convention as `DRY_RUN` in the other targets.
- `os.walk` without `followlinks` skips a symlinked directory silently, so it is not counted in "skipped".
- The working tree diff against BASE also shows `docs/features/briefs/M0.3.md` (uncommitted, not part of this task).

### Not reviewed
- The full `make check` / `make check-task` gates (left to the implementer).
- What an interrupted export leaves behind (temp-file leftovers at the destination): reasoned about only. A leftover
  `.name.tmp` is untracked, so the next export is refused as dirty, which is visible.

## Round 2 — b1e5a75 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the finding 1 probe on b1e5a75 with temp dirs and a nested value: data/ held
`{"x": [1, {"y": true}]}` and the committed destination held `{"x": [1, {"y": 1}]}`. It is no longer skipped as
equal JSON. Export refused it as a conflict (the destination is unknown to the manifest), exit 1. After I committed a
reformatted `{"x":[1,{"y":true}]}`, the same export reported it unchanged. I also mutated `same_json` and
`same_content` four times in the falsify worktree. Reverting to `==`, using `==` in the dict recursion, dropping the
type check and ignoring dict keys each turned `test_data_archive.py` red (3 failures, 1 error). Unmutated, all 29 tests
pass.

### Findings
none

### Done-when
- Finding 1 of round 1 is fixed: `same_json` is type-strict and recursive, `same_content` calls it, and the new
  `test_json_with_different_types_is_exported` covers `true` vs `1` and `2` vs `2.0`.
- All other items are unchanged since round 1 (the fix touches only `same_json`/`same_content` and one test).
  `make check` and `make check-task` are still for the implementer to run.

### Observations
- Round 1's non-blocking test gaps are still open, as the implementer says.
- At the implementer's request, I fixed one Markdown lint issue in round 1: the inline code span at old lines 32-33
  was split across two lines. I moved the whole span onto one line; the wording is unchanged.

### Not reviewed
none
