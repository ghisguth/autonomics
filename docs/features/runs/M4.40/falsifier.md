# M4.40 — falsifier

## Round 1 — 41c7be6f (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I neutered the fix in the scratch worktree
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M4.40`: first by deleting the `Digest(output, data.Weekly);`
call from `Render` — the build failed there, because the now-unused private `Digest` method trips the
analyzer-as-error (IDE0051 class), which itself pins the single call site; then by turning the empty-digest guard
into an always-return (`weekly.Digest.Count >= 0`). The second mutation compiled and made exactly the two claimed
tests red — `RenderShouldPrintTheWeeklyDigestAfterTheWeeklyTable` (heading index -1, should be greater than 46) and
`RenderShouldPrintNoWeekOfLineWhenDigestWeekStartIsNull` (text should contain "## Weekly Digest" but did not) —
total: 19, failed: 2, succeeded: 17, the same shape as the claim's red-tests.log; the empty-digest guard test stayed
green. I restored the file (worktree clean). I re-ran both Done-when suites at HEAD: MarkdownReportTests 19/0 and
ExportComponentTests 12/0, matching the claim.
### Findings
none
### Done-when
- `Digest` step after `Weekly` in `MarkdownReport.cs` — met: called right after `Weekly(output, data.Weekly)`; count 0
  prints nothing (no heading, no `_No data in range._` — it does not go through `Table`); `## Weekly Digest` heading;
  `**Week of <yyyy-MM-dd>:**` + blank line only when `DigestWeekStart` is set (`Day` is the file's existing
  yyyy-MM-dd invariant helper); one `- <Text(observation.Text)>` bullet per observation in response order; no trailing
  blank line, per the Amendment (the next `Heading` adds exactly one, so the render matches the body's shape).
- New tests in `MarkdownReportTests.cs` — met: the three named tests present; red-at-Base proven by the neutered-guard
  experiment above and the claim's log; tabs everywhere (no line in the file starts with a space); the heading-order
  test unedited; waiver `// passes-at-base: pins that an empty digest prints no section` at line 306, one tab,
  directly above its `[Fact]`, the Amendment's exact wording.
- Golden `Baselines/ExportMarkdown.md` byte-identical — met: `git diff 946eacbb..HEAD --stat` touches only
  `MarkdownReport.cs`, `MarkdownReportTests.cs` and `API.md`; the golden contains no "Weekly Digest"; the golden test
  and the route-equality assertion pass at HEAD (12/12 re-run).
- API.md — met: "fourteen sections", Weekly Digest listed fourth (matching the `Render` call order), and the
  always-present-heading sentence carves it out in the same bullet ("except Weekly Digest, the one section whose
  heading appears only when the digest is non-empty").
- No SPA rendering, no baseline PNG change — met: no `ClientApp/` file and no PNG in the diff; the claim's visual.log
  shows 76 passed, 20 skipped, exited 0 (I did not re-run the container: the SPA is byte-identical, so the result
  cannot move).
- `make check` then `make check-task` green — the claim shows `make check` GREEN with "2 new C# tests fail at BASE,
  1 waived (passes-at-base)", consistent with my experiment (2 fail without the fix, 1 waived); I did not re-run the
  gate (check-task is the implementer's after this GO).
### Observations
- The brief body ends `Digest` with `Line(output);` and inlines `week.ToString("yyyy-MM-dd", Invariant)`; the
  Amendment wins on the blank line, and the implementation reuses the existing `Day` helper — the brief's Scope says
  reuse, and `Day` is exactly that format string, so nothing is duplicated.
- Done-when item 2 also asks that `Data()` gain `Digest = [], DigestWeekStart = null`; M4.38's landing already
  carries `Digest = []` in `Data()` (MarkdownReportTests.cs:439) and `DigestWeekStart` is null by default, so there
  was nothing left for M4.40 to add.
- The commit subject uses area `api:` rather than the brief plan's `export:`; `export` is not in tools/check.py's
  AREAS (the history gate would reject it) and prior export commits (d19660f, 6e12e96) use `api:`; the claim
  discloses this.
### Not reviewed
- `make check` / `make check-task` as a whole and the `make visual` container run (log verified; no SPA or baseline
  change in the diff); the rest of the ComponentTests suite beyond the Export class.
