# M6.29 — falsifier
## Round 1 — 75b71454 (first pass)
**CODE:** n/a (T0/T1 group; no T2)
**Class:** n/a
**TASK (M6.29):** GO
**TASK (M6.30):** GO
**TASK (M5.21):** GO
**TASK (M6.11):** GO
**Experiment:** I reverted each M6.11 production hunk in the scratch worktree and re-ran its new test, and re-ran every
T0 Done-when grep/sed at HEAD and its before-side at BASE. I expected each reverted hunk to turn its test red; all
three did, and all three suites are green at HEAD.
### Findings
1. none blocking
### Done-when
- M6.29 names both guards — met: `git grep -n SameOriginMiddleware -- docs/architecture/ARCHITECTURE.md` prints lines
  38 and 116; `SameOrigin:AllowedOrigins` prints 38 and 117; `SameOriginOptions` prints 95. At BASE
  `git grep -c SameOrigin` is empty (exit 1).
- M6.30 Version = 2 — met: `sed -n '104p' docs/architecture/ANALYTICS.md` contains `Version = 2`; BASE line 104 had
  `Version = 1`; `grep -rn 'Version = 1' docs/architecture/` exits 1.
- M5.21 prodserver gone + checklist — met: `git grep -n -i -w prodserver -- docs README.md ':!docs/features' ':!docs/ideas'`
  exits 1 at HEAD (14 lines at BASE); `grep -c '^## ' docs/infra/PUBLIC-EXPORT.md` prints 4; amendment applied (step 2
  `cp "$EXPORT/deploy/site.example.env" "$EXPORT/deploy/site.env"`, ends `rm -f "$EXPORT.tar" "$EXPORT-guide.tar"`;
  Known gaps names `tools/poc_parity.py` and `tools/poc_parity.yaml`). The 7 touched files match the Touch line.
- M6.11 delta row signed — met: in the worktree I reverted the delta row to `Clock`/`Number` and removed `Signed`; the
  new fact fails (15/16, only it red). At HEAD 16/16. `git diff BASE..HEAD -- .../ExportMarkdown.md` is line 147 only;
  the golden test passes 11/11 at HEAD, so the committed row is the actual output (amendment satisfied).
- M6.11 short-sleep rounding — met: reverting `Math.Round` on ReadinessThrottle.cs:125 makes the 8.3 h fact fire
  (`Fired` not `Clear`, 33/34). At HEAD 34/34.
- M6.11 spa threshold — met: reverting `Math.round` on ThrottleCardView.tsx:104 gives title `vs 4h 5m` (13/14, only the
  new case red). At HEAD ThrottleCardView + RunGroupView pass 62 vitest tests.
- M6.11 docs + visual — met: `MarkdownReport.cs` class summary and the `API.md` bullet state the signed delta row; no
  baseline PNG is in the diff and the visual fixture uses `shortSleepHours: 5` (exact, no drift), so no baseline change.
  `make visual`/`make check`/`make check-task` not re-run here (skill: gate is the implementer's); no evidence against.
### Observations
`docs/infra/PUBLIC-EXPORT.md` has no trailing newline while the brief's Part 2 block ends with one, so it is not
strictly byte-identical; cosmetic, and no `make check` rule reads a final newline.
### Not reviewed
none