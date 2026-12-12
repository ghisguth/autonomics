# M5.8 — falsifier

## Round 1 — a675cb9f (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I did three things. (1) In `worktrees/falsify-M5.8` I put `(313, 12)` back into both `KEEP` and
`KEPT_NAMES`, so the keep-list test stays consistent. I expected only `test_no_elevation_field_is_kept` to fail, and
it did (1 failure, naming `(313, 12)`). (2) I reverted `tools/fit.py` to BASE. I expected red, and 4 tests failed,
the same 4 the claim names. (3) I reran `make samples` from the POC archive with DATE=2026-12-06. I expected the
committed bytes, and `git status` was clean afterwards, so the regeneration is reproducible. I also ran a byte diff
of BASE against HEAD for each zip's FIT. No byte outside the 13 elevation fields and the CRC changed.

### Findings
none

### Done-when
- KEEP and KEPT_NAMES drop the 13 pairs — met: diff of `tools/fit.py` and `tools/tests/test_fit.py`. The keep-list
  test passes at HEAD.
- New test fails at BASE — met: with BASE `fit.py`, `FAILED (failures=4)`, and it is one of the four. Mutation (1)
  shows it catches a single re-kept pair alone.
- `(20, 78)` and `(19, 21)` now assert invalid bytes — met. The HR, power and set assertions are unchanged.
- Zips regenerated; only `90000000010.zip` changed — met: `git diff --stat ad5e2567` lists 4 files, all in Scope.
  `90000000011.zip` is byte-identical: its BASE FIT has no value in any of the 13 pairs. I reran `make samples` in
  my worktree and got no diff.
- No elevation left — met: a walk of both HEAD FITs with `fit.walk` finds no value in any of the 13 pairs.
  `fit.unclean` is empty, every developer field is 0xFF, and `fit.scrub(new) == new` holds (idempotent). The FIT
  length is unchanged (277014 and 41354 bytes). The valued fields hold no other altitude, vertical-speed or
  elevation field. The events present are 0, 13, 14 and 39: timer, two HR alerts and one undocumented id. None is
  `elev_high_alert` (45) or `elev_low_alert` (46).
- Counts per pair — met: my walk gives exactly the counts in the claim. (18,22) and (18,23) 1 each, (19,21) and
  (19,22) 15 each, (20,78) 3223, (312,13/14/26/74) 14 each, (313,8/9/12) 6 each, and (20,2) never valued.
- HR, speed, distance, power and cadence keep their bytes — met: 0 differing bytes outside the elevation fields and
  the CRC.
- Gate catches stale zips — met: BASE `90000000010` FIT under HEAD `KEEP` gives `fit.unclean` = the 12 valued pairs.
- DATA.md — met: altitude has left the kept list, and the new sentence matches the brief. No added line is over
  120 columns. The only long line is the line-19 diagram from BASE, which is box characters measured in bytes.
- `make check` / `make check-task` — not re-run by me (the implementer's gate).

### Observations
`90000000010_meta.json` still holds elevation aggregates. The brief lists this under Follow-up (out of scope). Old
bytes stay in git history, which the report should say.

### Not reviewed
C# goldens and component tests on the new zip (left to `make check-task`). No C# reads FIT elevation, per the brief.
