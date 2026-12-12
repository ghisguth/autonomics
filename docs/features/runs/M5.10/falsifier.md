# M5.10 — falsifier

## Round 1 — a99fd038 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M5.10`, one Edit at a time in `tools/samples.py`, each run with
`python -m unittest test_samples` and restored before the next: (1) dropped the `if key in out` guard of the gain
loop, expecting the strength meta to gain keys: red, `['elevationGain', 'elevationLoss'] is not false`; (2) set
`SYNTHETIC_GAIN = 60` (int): red, `60 is not an instance of <class 'float'>`; (3) dropped `maxVerticalSpeed` from
`NULL_ELEVATION`: red, `6.8125 is not None`; (4) call site back to `= meta` (Base behaviour): red,
`(111.25, 222.5) != (60.0, 60.0)`; (5) `out = meta` (rewrite the input in place): stayed green, 28 OK (see
Observations). Worktree clean after each restore.

### Findings
none

### Done-when
- samples.py writes the synthetic values for existing keys only, on a copy — met: code read; mutations 1-4 red;
  splits rebuilt as new dicts, so the nested input is not mutated either.
- `make samples` rewrites only those lines of the run meta — met as far as checkable without the POC:
  `git diff --stat 57f69cc -- resources` shows one file, 26/26 lines; every added line is `60.0`, `null` or `0.0`
  on a listed key; no key added or reordered. The first split's four fields were already `0.0` at Base, hence 26
  rather than 30 lines. Second-run idempotence not re-run by me (needs the POC path).
- New `ScrubTest` case, fails on Base — met: mutation 4 above; asserts synthetic values, absence of every invented
  number in the output text, and no elevation key on the strength meta.
- C# tests unchanged, no literal edited — met by inspection: no `.cs` in the diff; the only consumers are
  `ActivitiesComponentTests.cs:71`/`:181` (read the meta file) and the Hilly rule (60.0 over 9520.94 m is about
  6.3 m/km, above 5). No C# code reads the nulled fields. Not run by me.
- DATA.md sentence and samples.py docstring clause — met: both present in the diff.
- `make check` / `make check-task` green — `make check` per claim; check-task is the implementer's next step.

### Observations
- No test pins "the input dict is not mutated" (mutation 5 survives); the copy is there and the mutation is not
  observable in output, so this is informational.
- DATA.md and the docstring keep a short ragged line after the inserted clause (the line ending in "golden test
  needs is", and the docstring line ending in "An"); reflowing is optional.
- The brief's diagnosis said all six splits held real values; the first was already `0.0` at Base.

### Not reviewed
C# unit and component suites and the full Python suite (left to `make check-task`); the `make samples` regeneration
and its second run (needs the POC path, not given to me).
