# M3.1 — falsifier

## Round 1 — fb0ed9d6 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I added four vacuous tests to `ActivityProjectorTests.cs` (an expression-bodied `[Fact]`, a waived
expression-bodied neighbour, a `[Theory]` with `[InlineData('[')]`, one more `[Fact]` after it) plus a production touch
and called `check_tests_fail_at_base` with real dotnet; I expected FAILs for three of them; it printed only INFO
`0 new C# tests fail at BASE, 2 waived (passes-at-base)`, so the gate went green. Nine one-hunk undos in `check.py`:
five went red, four survived (string stripping, build-without-CS, timeout, C# copy to BASE).

### Findings
1. The parser fails open on a char literal `'['` inside an attribute. `cs_attribute_end` strips only `"..."` strings,
   so `[InlineData('[')]` never balances. The scan runs to EOF and every test from there to the end of the file is
   silently never checked. `cs_test_methods` returns `{}` for a file whose only test carries `[InlineData('[')]`. The
   real run above also dropped `VacuousCharTheory` and `VacuousAfterChar`. Smallest fix: strip char literals
   (`'(?:\\.|[^'\\])'`) along with strings. Add a red test that has a test after it.
2. The body-line waiver leaks across expression-bodied tests. `cs_waived` takes the first non-blank line after the
   declaration as the "body". For `public void A() => X();` that line is the next test's `// passes-at-base:` marker,
   so A is waived by its neighbour. The repo already has one expression-bodied test
   (`SyncRunStoreCoolDownTests.cs:14`). Real run: `VacuousExpressionBodied` was counted as waived. Smallest fix: look
   at body lines only when the declaration does not contain `=>` or end in `;` (or only after a `{`). Add a red test.
3. Proof gaps (each Edit survived the full suite of 180 tests). (a) `cs_base_outcome` with the build branch reduced to
   `if build is None:` (a non-CS build failure read as "does not compile", INFO): nothing went red. The brief says
   the exit codes are never conflated, and a crashed run must have a red test. (b) `dotnet_step` returning exit 0 on
   `TimeoutExpired`: nothing went red. The Done-when says a timeout is a FAIL; there is no test. (c)
   `cs_attribute_end` without `CS_STRING.sub`: nothing went red. No test has brackets inside a string. Smallest fix:
   one fake-dotnet case each (build exit 1 with `error MSB…`/`SA…` and no CS → FAIL; `TimeoutExpired` → FAIL;
   `[InlineData("[x")]` found).

### Done-when
- check.toml `profile = "full"`, comment updated — met (diff; `test_the_repository_profile_is_full`).
- New C# test passing at BASE FAILs at its attribute line unless waived — NOT met for the inputs in findings 1 and 2.
  The implementer's real run shows it for plain block-bodied tests.
- Theory/Skip semantics and multi-line attribute scan — met for `[InlineData(\n 3)]`, `[Trait]` and comments (the
  Theory and-ing mutation went red). NOT met for `[InlineData('[')]` (finding 1).
- Decision (a) comment-only rule — met. The `has_code_change` mutation went red. My probes: `var s = "/*";` and
  `x; // c` count as code.
- Restore first, then `build --no-restore`, with the exit codes kept apart — the code does this; the build-without-CS
  FAIL path has no test (3a).
- An absent id, a missing report, a timeout or a restore error is a FAIL — absent id and missing report met (the
  mutation went red). Restore is tested. Timeout is not tested (3b).
- Red proofs in `test_check.py` — mostly present. Missing: build failure without a CS error, timeout, brackets in a
  string.
- Falsifier experiment (vacuous `[Fact]` in Analytics.Tests) — I ran it at function level with real dotnet (see
  Experiment), without a commit (I never commit). A plain block-bodied test is reported per the implementer's claim.
- DECISIONS 35 entry, DECISIONS 21 and AGENTS.md wording, docstring — met (diff).
- `make check` / `make check-task` — not re-run by me (that is the implementer's gate). The Python suite shows 180 OK
  at fb0ed9d6.

### Observations
- Also fail-open, not seen in the repo today: `[Fact] public void A() {}` on one line (A is skipped and B gets A's
  attribute line), `[Trait(...), Fact]` and `[Xunit.Fact]` (no match), and C# raw-string lines that start with `//` or
  `/*` (counted as comments by `comment_lines`). Nested and generic classes, or `class X` inside a raw string, give a
  wrong id and fail loudly ("no entry in the BASE test report"). That is a false red, not a silent pass.
- The C# copy to BASE has no fake-dotnet proof (the mutation survived); the implementer's real run covers it.
- An SA analyzer error in a new test file at BASE reads as "build failed without a compile error", a FAIL (I hit
  SA1202 while building my probe). That is consistent, because HEAD would fail `make check` too.

### Not reviewed
Component-test projects at BASE with Docker (Testcontainers); `run_task` end to end via `tools/check.py task`.

## Round 2 — 0bef22ed (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round-1 real-dotnet experiment at 0bef22ed (the same four tests and production touch in
`ActivityProjectorTests.cs`, `check_tests_fail_at_base` against HEAD). I expected three FAILs and the waived test
waived. It FAILed `VacuousExpressionBodied` (line 20), `VacuousCharTheory` (27) and `VacuousAfterChar` (31), and
`WaivedNeighbour` raised no finding. Each fix hunk undone alone turned its new test red: the char-literal alternative in
`CS_STRING` (`test_a_char_literal_bracket_does_not_hide_the_tests_after_it`), the `=>` guard in `cs_waived`
(`test_an_expression_bodied_test_does_not_read_the_next_tests_waiver`). The round-1 survivors now die too: the build
branch cut to `if build is None:` and `dotnet_step` answering exit 0 on `TimeoutExpired` both fail
`test_a_build_failure_without_a_compile_error_and_a_timeout_are_fails_not_red_tests`.

### Findings
none

### Done-when
- Findings 1 and 2 of round 1 — fixed: the real run above, plus my parser probes (`char_bracket` now finds both tests,
  and the expression-bodied test is no longer waived by its neighbour).
- Finding 3 (a) and (b) — fixed: both mutations go red (above). The Python suite has 183 tests, all OK, at 0bef22ed.
- Other Done-when items — unchanged since round 1 (met there). `make check` / `make check-task` not run by me.

### Observations
- Still unpinned: dropping the `"..."` string alternative from `CS_STRING` (keeping only char literals) survives all 183
  tests. The behaviour is right (my probe finds the test after `[InlineData("[x")]`), and no Done-when item names it.
- The round-1 observations still stand: one-line `[Fact] public void A() {}`, `[Trait(...), Fact]`, `[Xunit.Fact]`,
  raw-string lines starting with `//`. None of these occurs in the repo today.

### Not reviewed
Component-test projects at BASE with Docker; `tools/check.py task` end to end.

## Round 3 — c5bc970c (re-check of round 2 after make land: two waivers)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I weakened the comment rule at c5bc970c, one Edit at a time, to see whether the two newly waived guards
still bite at HEAD. Counting Python `"""` lines as comments turned
`test_python_docstring_and_block_comment_code_after_it_count_as_code` red. Counting a code line next to a `//` or `#`
line as a comment turned `test_a_code_line_next_to_a_comment_still_fails` red. Then I ran `check_tests_fail_at_base` on
main against BASE a4ceda9d. I expected only those two waived. It printed INFO
`18 new Python tests fail at BASE, 2 waived (passes-at-base)`: the other 18 new tests are still judged and fail at BASE.

### Findings
none

### Done-when
- Waivers honest — met. At BASE `check_tests_changed` failed every code change without a test, so both guards pass
  there by construction. Each marker is a `# passes-at-base:` line with a reason, directly above its `def`
  (`git diff fd6952b..HEAD`, two added lines). Both guards fail at HEAD when the rule is weakened (Experiment).
- Production code — unchanged since round 2 (`git diff 0bef22ed HEAD -- tools/check.py` is empty).
  The other Done-when items were met in rounds 1 and 2.

### Observations
- The round-2 observations still stand.

### Not reviewed
`make check-task` re-run (the implementer's gate).
