# M0.16 — falsifier

## Round 1 — 38e0d05 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** NO-GO
**Experiment:** I ran check and 27 write commands (add, promote, retier, reject, block, unblock, note, depends,
cancel, fail, batch-start, batch-add incl. --next, batch-remove, start, end, batch-facts, save-brief, batch-end, show,
refusals included) on one fixture with tools/ at Base 7481039 and at 38e0d05, colors off and forced on, and diffed the
normalized transcripts; I expected a difference somewhere; they are identical except argparse's usage line on stderr
(it now lists brief,report). Then I neutered five lines of tools/arg.py one at a time and ran test_arg: the `[after]`
TERMINAL guard in row_lines (`if True`), the `not waits` guard of `blocked:` in order_state, the "(on disk, not yet
registered — `start` records it)" line in brief_stage, and the per-task prefix of group notes all stayed green
(80 OK); replacing the in-progress `why` went red (next goldens).
### Findings
1. Done-when "`arg.py check` and every write command produce byte-identical output to Base on the fixture (a test)"
   has no test; the behaviour holds today (experiment above) but nothing pins it — no test in tools/tests/test_arg.py
   compares check/write output with Base — smallest fix: a golden transcript of check + every write command (and
   refusals) on the ArgCase fixture, generated with Base's arg.py and committed under tools/tests/golden/.
2. The brief's failing example is still failing on the real registry:
   `COLUMNS=80 .venv/bin/python tools/arg.py order` has a longest line of 91 characters (measured in Python; 7 rows
   over 80, e.g. `25. lane 1  M1.18 … waits  after M1.8, M1.9, M1.10, M1.11`); the brief says "after: at most 80". The
   `max(20, …)` title floor plus an uncut `after` tail overflows; the fixture test passes only because its tails are
   short. The trap note excuses widths under 67 for status rows, not this — smallest fix: cut or wrap the tail (or
   the state) when the floor wins, and add a fixture row with four unmet deps to the width test.
3. Ported inventory rows with no proof (mutants survived, `tools/tests/test_arg.py` stays green): row 16 `[after]` only
   on non-terminal rows (`row_lines` TERMINAL guard -> `True`); row 48 `blocked: <notes>` only when no dep is unmet,
   else `waits` (`order_state`, drop `and not waits`); row 38 "(on disk, not yet registered — `start` records it)"
   (`brief_stage`, line removed); group notes prefix `M1.7: ` (`notes_lines`). Smallest fix: a cancelled row with an
   open dep in GOLDEN, a blocked row with an unmet dep in the order test, an unregistered on-disk brief for the next
   task in one next test, and a two-task group with notes.
### Done-when
- COLUMNS=80 NO_COLOR=1 status/order on the fixture: <= 80, hang at 27, no ESC — met on the fixture
  (test_no_line_is_wider…_hangs_at_27, OrderGoldenTest.test_no_line_is_wider…); on the real registry status/next
  are <= 80 chars but order is 91 (finding 2).
- --color always (also NO_COLOR=1) italic `1;3;33` without a brief, `1;33` with one; --no-color / NO_COLOR auto plain —
  met: test_an_id_without_a_brief…; real registry `NO_COLOR=1 arg.py --color always status` has 64 italic ids and
  `\x1b[1;33mM0.16  \x1b[0m`; `--color=never` and NO_COLOR=1 auto print no ESC.
- `[after M0.2, M0.3]` and `rejected x2` — met (test_unmet_dependencies_and_rejections_end_the_row).
- status marks, M4 under POOL, status-short summaries — met (test_marks_summaries_and_the_pool, goldens).
- next on an in-progress task: BRIEF [x] + path, START since, IMPLEMENT YOU ARE HERE, three lines, notes pointer — met
  (test_the_runbook_marks…, test_long_notes_are_cut…).
- `make brief ID=M0.16 ARGS=--cat` prints the brief — met (diff against the file: identical); unknown id —
  `refused: brief not found for M9.9`, arg.py exit 1 (make reports 2, as make does).
- Goldens for status, status-short, next, order, plain and --color always, red at Base — met (new files; Base has no
  --color); updated assertions listed in the claim.
- check and write commands byte-identical to Base (a test) — NOT met: no test (finding 1); behaviour verified by hand.
- make check / make check-task green — not re-run (implementer's gate; check claimed green at 38e0d05).
### Observations
- parse_color_choice strips a bare `--color`/`--no-color` argv word even when it is an option value, and `--color X`
  swallows a following `always|never|auto` positional; harmless for today's commands.
- highlight runs per wrapped line, so a `rejected x2` split across lines loses its color (f428 does the same).
- `awk length` counts the `…` as 3 bytes; char widths above are measured with Python.
### Not reviewed
place_step lane affinity (unreachable with lanes = 1); mdcat/defaults paths beyond the existing mocks; scorecard
wall-clock arithmetic on unreadable stamps.

## Round 2 — 26e28fd (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I swapped Base's tools/arg.py and tools/check.py (7481039) into the worktree under 26e28fd's tests and
ran WriteCommandsGoldenTest; I expected it to pass if the golden really is Base's bytes; it passed. Back on 26e28fd I
made `cmd_note` print one extra line; the golden test went red. I re-applied every round 1 mutant (TERMINAL guard on
`[after]`, `not waits` in order_state, the not-yet-registered line, the group notes prefix) and neutered the new
`after` tail cut; each turned exactly its new test red (86 run, 1 failure each).
### Findings
none
### Done-when
- check and write commands byte-identical to Base (a test) — met: WriteCommandsGoldenTest passes with Base's arg.py,
  fails on a changed write message.
- Failing example `COLUMNS=80 arg.py order` — met on the real registry: maximum is 79 characters (measured in Python
  characters; `awk length` counts `…` as 3 bytes). At 67/100/120 the maximum is 67/98/118.
- The other items are unchanged since round 1 (met); `arg.py` changes since then are only in `order_row`.
### Observations
- At COLUMNS=72 `next` prints a 78-character line: the stage-3 header
  `3. IMPLEMENT   [ ] <- YOU ARE HERE   pick ONE lane, in this checkout on main` is never wrapped.
  The Done-when tests only at 80, where it fits.
- The write-command golden covers plain output only. Round 1's colored transcript matched Base too.
### Not reviewed
Same as round 1.
