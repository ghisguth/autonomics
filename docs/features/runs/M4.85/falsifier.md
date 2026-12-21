# M4.85 — falsifier

## Round 1 — cb587530 (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I made the hook `exit 0` unconditionally and dropped the `core.hooksPath` line from the test's
`setUp`; I expected each refusal to go red; both did (failures=1 each). Dropping `tests` from `AREAS` turned the
accept test red too (errors=1). Then I mutated every added branch of the diff (cmd_subject, its dispatch, the
hook's venv test, the start-task and bootstrap `git config` lines): every one went red except two proven
equivalent. I expected all mutations to survive none; the two survivors are equivalent by construction, and the
end-to-end probe confirmed rebase still replays a bad-subject commit.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `tools/hooks/commit-msg`: `exec …` → `exit 0`; ran `-k test_subjects_outside_areas_are_refused` | Done-when 5 (falsifier exp 1), fix: tools/hooks/commit-msg:12 | caught: FAILED (failures=1) |
| E2 | `test_check.py` `setUp`: removed the `core.hooksPath` config line; ran the refusal test | Done-when 5 (falsifier exp 2) | caught: FAILED (failures=1) |
| E3 | `tools/check.py:77-78`: dropped `"tests"` from `AREAS`; ran the accept test | Done-when 5 (falsifier exp 3), fix: tools/check.py:77 | caught: FAILED (errors=1 — `tests: x` commit now raises CalledProcessError) |
| E4 | `cmd_subject`: `if SUBJECT.match` → `if True` (never refuses); ran the subject-file test | fix: tools/check.py:3057-3060 | caught: FAILED (failures=1, bad.msg exited 0) |
| E5 | `cmd_subject`: `read_text(path).split("\n",1)[0]` → whole text; ran the subject-file test | fix: tools/check.py:3054-3059 | equivalent: `SUBJECT` has no `$` and no `re.MULTILINE` and every alternative ends `\S` (cannot cross a newline), so `match` on the full text ≡ `match` on the first line; test green confirms |
| E6 | hook: `[ -x .venv/bin/python ]` → `[ ! -x … ]`; ran the accept test | fix: tools/hooks/commit-msg:7 | caught: FAILED (errors=1 — `/usr/bin/python3` lacks PyYAML, re-derived: `ModuleNotFoundError: No module named 'yaml'`, and `check.py:55` imports yaml at top level) |
| E7 | `main`: `args.command == "subject"` → `"nope"` (dispatch skipped) | fix: tools/check.py:3658 | caught: FAILED (failures=1) |
| E8 | `tools/arg.py:2193` start-task `git config core.hooksPath` line deleted; ran `-k StartTest` | fix: tools/arg.py:2193 | caught: FAILED (errors=1: test_start_commits_records_base_and_clears_markers) |
| E9 | `Makefile` bootstrap `git config core.hooksPath` line deleted; ran the bootstrap test | fix: Makefile:96 | caught: FAILED (failures=1) |
| E10 | `git checkout --detach 76bde39e` in the scratch worktree, HEAD's `test_check.py` copied in, ran `CommitSubjectHookTest` | Done-when 4 (red on Base) | caught: FAILED (failures=3: refusals, subject command, bootstrap pin; accept green at BASE as its passes-at-base no-regression comment says) |
| E11 | temp repo under the worktree: hooksPath set, `test: bad` committed `--no-verify` on a branch, `git rebase main feature`, then `tests: ok` and `test: y` commits | Done-when 6 (make land rebase unaffected) | caught: rebase exit 0 replaying `test: bad`; `tests: ok` accepted; `test: y` refused exit 1 |
| E12 | inspection (no mutation): hook `checkout=$(cd -- …) \|\| exit 1` — the `||` branch | fix: tools/hooks/commit-msg:6 | equivalent: the hook file exists wherever git runs it, so `dirname $0/../..` always exists and `cd` cannot fail; if it somehow did, `$checkout` would be empty, `exec` would fail and the commit would be refused either way |
| E13 | `tools/check.py:3544-3546`: the `subject` subparser deleted; ran the subject-file test | fix: tools/check.py:3544 | caught: FAILED (failures=1 — argparse `invalid choice: 'subject'`, exit 2) |

Every production branch the diff adds is named: `check.py:3054-3059` (E4, E5; the else/stderr path runs in E10's
refusals and the direct commands), `check.py:3544` (E13), `check.py:3658` (E7), `commit-msg:6` (E12),
`commit-msg:7` (E6), `arg.py:2193` and `Makefile:96` (E8, E9 — straight lines, not branches, mutated anyway).

### Findings
none

### Outside the change
none

### Done-when
- `check.py subject <file>`: 0 on a valid first line, else 1 + one stderr line in check_history's wording, reusing
  SUBJECT/AREAS — met: `check.py subject good.msg` → `good exit 0`; `bad.msg` → exit 1 with the one stderr line
  `subject 'test: x' is not 'area: text' (areas: …)`; wording matches `check_history` (check.py:1664) minus the sha
  prefix; no second regex (E4/E5/E7 show the one regex is load-bearing).
- `tools/hooks/commit-msg` executable `#!/bin/sh`, checkout's `.venv/bin/python`, `python3` fallback — met:
  `git ls-files -s` → `100755`; `head -1` → `#!/bin/sh`; E6 shows the venv branch is the one tests exercise, and
  the python3 fallback is re-derived to fail closed on this machine (no PyYAML), as the brief specifies.
- `core.hooksPath=tools/hooks` (relative) set by `make bootstrap` and idempotently by `make start-task` — met:
  `make -n bootstrap` line 1 is the `git config`; `tools/arg.py:2193` sets it before start prints; StartTest 17
  tests OK at HEAD (E8 red when the line goes).
- `CommitSubjectHookTest` red on Base, green after; refusals leave HEAD unmoved; registry subjects accepted;
  subject-file exits — met: E10 red at BASE (3 failures), 4 tests OK at HEAD, `refuses()` asserts HEAD unmoved,
  E1/E2/E3 red.
- arg.py commits and `make land`'s rebase still work; `test_arg.py` stays green — met: E11 rebase exit 0; StartTest
  OK; the full suite per the claim (`make test-py` 830 OK) and `make check` green after each commit — not re-run
  here per contract.
- Docs: DECISIONS 78, AGENTS.md Rules line, README lanes mention — met: all three in the diff; DECISIONS 78 has
  what/why/`1bc5d520`/relane `86a2bfeb`/M3.41 family; AGENTS.md 15038 bytes < `AGENTS_LIMIT` 24000; README bullet
  sits in the lanes/commits section.
- Falsifier experiments (hook exit 0; unset hooksPath; drop `tests` from AREAS) — met: E1, E2, E3, each red.
- `make check` then `make check-task` green — pending: check-task runs after the GO (implementer/main), `make check`
  claimed green after each of the 5 commits and not re-run here.

### Observations
- `tools/tests/test_arg.py` is not in the brief's Touch list, but the diff adds one pin assertion to `StartTest`
  there (disclosed in the claim; the file is named in Done-when 5). Read as in-scope; flagged for the record only.
- The 5th commit (`cb587530`) goes beyond the brief's 4-line commit plan; its subject is valid and the plan checks
  planned subjects, so nothing refuses it.
- Hook failure mode without `.venv` is a raw PyYAML traceback refusing every commit (fail closed). Brief-specified
  fallback and disclosed in the claim; a cleaner message would be a follow-up, not a defect here.

### Not reviewed
none (full `make test-py` and `make check` not re-run, per contract; all Done-when commands re-run in the scratch
worktree).
