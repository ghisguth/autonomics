# M5.1 — falsifier

## Round 1 — 1d22628c (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made three mutations in my falsify worktree, each expected to turn a new test red, and all three did.
(1) In `poc_parity.run` I changed the guard `if not args.report:` to `if False:`. Result:
`test_no_report_exits_2_without_a_request` went red with an ERROR, and the other 40 tests stayed green.
(2) I restored `tools/data_archive.py` to its BASE version. Result: both
`test_bad_from_is_a_one_line_error` and `test_missing_to_names_the_variable_without_a_sibling_path` failed.
(3) I put the old sibling path back into the `ArchiveScanner.cs` message. Result:
`ScanOfAMissingArchiveShouldSayHowToCreateIt` failed on `FROM=<archive dir>`, so the red the implementer could not
confirm is now confirmed. I also moved the guard below `Api(...)`. The tests stayed green, which is correct: the
constructor sends no request, and the first request comes after `read_report`. I reverted every mutation, and HEAD is
green (41 + 30 Python tests, plus the scanner test).

### Findings
none

### Done-when
- Grep prints nothing — met: in the lane, `git grep -n '\.\./FitnessHealth' -- . ':!docs/features' ':!docs/ideas'`
  printed nothing (rc 1). A bare `FitnessHealth` remains only in `README.md:8` and the `POC-PORTING.md:1` title.
  The brief allows both.
- `make -n` outputs — met. `data-import POC_DIR=/x` gives `--from '/x/data'`, and `data-import` alone has no
  `--from`. `FROM=f POC_DIR=/x` gives `--from 'f'`. `data-export POC_DIR=/x` gives `--to '/x/data'`.
  `parity POC_DIR=/x` gives `--report '/x/data/progress_report_2026-11-18.md'`. `parity REPORT=r` (with or without
  `POC_DIR`) gives `--report 'r'`, and `parity` alone has no `--report`. The help width is unchanged from BASE
  (180 rendered, 150 source).
- New poc_parity test — met. It checks exit 2, empty stdout, one `error:` line containing `REPORT=`, and no server hits.
  Mutation (1) turns it red. Run by hand, the CLI prints the new message and exits 2.
- data_archive tests — met. Both tests check for `FROM=<archive dir>` / `TO=<archive dir>` and the absence of `../`.
  Mutation (2) turns them red.
- Scanner test asserts `FROM=<archive dir>` — met; mutation (3) turns it red.
- Report lists every changed tool message under "Tool output contract" — not yet checkable: the report is written after
  this round. The claim lists all three changes (data_archive import/export, poc_parity, both seeder sites).
- `make check` / `make check-task` — make check is claimed green. make check-task belongs to the implementer after
  the stamp.

### Observations
- `tools/poc_parity.py:679` adds `# arg-allow: dup-func` to `build_parser`. Editing its `--report` line brought the
  function into the dup-func scan, and it is about 80% like the other tools' argparse builders. This is the documented
  waiver (AGENTS.md), with a reason, and it is not an analyzer suppression. It is the first `dup-func` waiver in
  the repo. The report should name it.
- `SeedCommand.cs:61` badge text has no test, as the claim says. The brief did not ask for one.
- `test_bad_from_is_a_one_line_error` throws away `code` in its new no-FROM call. Exit 2 is asserted only in the TO
  test.

### Not reviewed
I did not run `make check` again. I read the doc rewording only in the diff and did not render it.
