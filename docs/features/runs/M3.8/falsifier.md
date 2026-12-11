# M3.8 — falsifier

## Round 1 — 3cc87bf3 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In falsify-M3.8 I appended `body { letter-spacing: 1px; }` to `ClientApp/src/index.css` and ran the
real, unstubbed `check.check_visual(".", "HEAD")` (docker up, the nested `visual` lock taken by the check and by
`make visual`). I expected a FAIL that named the failing shots and the report path. It failed in 41 s with
`make visual exited 2 ... (report: /private/tmp/autonomics/Autonomics/visual/report/index.html ...)`
followed by 20 lines like
`1) [desktop-light] › visual/interactions.spec.ts:5:1 › garmin login dialog ...`. After reverting it gave INFO
`skipped: no SPA change since BASE`. Mutants: making the `shot_lines` regex match nothing turned VisualTest red, and
BASE's `check.py` with HEAD's tests gave 2 failures and 13 errors. Two mutants survived (Observations 1 and 2).
### Findings
none blocking
### Done-when
- `visual` check: skip, trigger set (src/, visual/, index.html, vite.config.ts, package*.json), batch always, lock
  `visual`, docker down is a FAIL "start Rancher Desktop" — met: the real run above, VisualTest, VisualWiringTest
  (`run_task` False, `run_batch` True), resource `visual` in `tools/resource-lock.sh`. The nested lock in Makefile
  `visual` is a no-op re-entry (AUT_LOCK_visual) and did not deadlock.
- `visual-baselines` in `make check`, INFO with no report, enforced in `check_report` (make end-task) — met:
  `make check` exit 0 with `visual-baselines ok`. VisualBaselinesTest and
  ReportTest.test_unlisted_baseline_png_fails_the_report pass, and both fail at BASE. In lane mode `check_report`
  diffs against the `base` that `fast_forward` writes (main before the lane), so only the lane's PNGs count.
- Report template's optional `## Visual baselines` section — met (`docs/features/templates/report.md`).
- Skills (frontend-ux, arg-implement, arg-falsify, arg-brief) — met. `.agents/skills` is a symlink to
  `.claude/skills`, OMP reads skills natively, and the agent files in all three harnesses only point at the skills
  (checked `.claude/agents`, `.agents/agents`, `.omp/agents`).
- README and AGENTS.md mention the check; AGENTS.md is 13421 bytes — met.
- Red tests — met (fail at BASE, see above).
- `make check` green — met (exit 0). `make check-task` and the runtime in the report are still to come (the
  implementer's job). My measured runtime was 41 s, build included, on a failing run. That is far under the brief's
  3-minute fallback threshold, so wiring it into check-task holds.
### Observations
1. Surviving mutant: `listed_baselines` scanning the whole report instead of only the `## Visual baselines` section
   (`return PNG_NAME.findall(report_text)`) keeps every Visual/Report test green. A PNG named only under `## Proof`
   would count as listed. A one-line test (PNG named outside the section must still FAIL) would pin the section rule.
2. Surviving mutant: `p.endswith("/" + name)` -> `p.endswith(name)` stays green. The `/` boundary is untested, so a
   listing of `light.png` would cover every `*-light.png` under the mutant.
3. `check_visual` cuts the shot lines at 20 without saying how many more failed. The real run had more than 20.
   "and N more" would help.
4. The template puts the `make visual` runtime inside the optional Visual baselines section. A report with no
   baseline change then has no obvious place for it, and a copied placeholder `runs-mobile-light.png` fails as
   "listed, did not change".
5. A PNG name in the reason text of a section line (for example "same as `b.png`") counts as listed.
### Not reviewed
Docker-down path end to end (Rancher Desktop not stopped; covered only by the stubbed test). `make check-task`
(excluded by the skill).
