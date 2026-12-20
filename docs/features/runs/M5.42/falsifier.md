# M5.42 — falsifier

## Round 1 — 4abe978f (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I compared the report's owner-evidence blockquote against `docs/features/registry.yaml` and tested the
comparator with a 1-character mutation (`9226` -> `9227`), ran `arg.lint_workflow_files` on the draft report alongside
planted personal-data and line-width controls, re-derived the cited CI/compose/doc facts, and ran `make check` in the
lane; I expected exact quote match, 0 lint findings, controls caught, and an untouched lane tree; the real report
matched (`True`, 0 findings, 0 lane diff lines, `check: GREEN`), while the mutated quote returned `False`, the planted
personal data returned 2 findings (`email`, `paths`), and the 125-char line returned 1 finding.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Compared blockquote to `registry.yaml` `M5.42` note; mutated `9226` to `9227` in memory | Done-when 1 | caught: real match `True`; mutated match `False` |
| E2 | Ran `git diff 4abe978f --stat` and `status --porcelain` in lane; checked main status | Done-when 2 | caught: 0 lane changes, only untracked `docs/features/reports/M5.42.md` in main |
| E3 | Checked report disclosures, `ci.yml:55`, `docker-compose*.yml`, and `PUBLIC-EXPORT.md:80-86` | Done-when 3 | caught: `GITLEAKS_VERSION: "8.30.1"`, 6 services with `MOCK=1`, gaps stated honestly |
| E4 | Ran `arg.lint_workflow_files`, redact/regex scans, plus planted email/path and 125-char controls | Done-when 4 | caught: 0 real findings (5 redact terms checked); controls fired (`email`, `paths`, width) |
| E5 | Ran `make check` in lane at `4abe978f` | gate: check | caught: `check: GREEN` (0 failures; `markdown`, `paths`, `email`, `redact` ok) |
### Findings
none
### Outside the change
none
### Done-when
- `docs/features/reports/M5.42.md` exists, follows `docs/features/templates/report.md`, and records every owner
  evidence item from the `M5.42` registry note — met: file exists; E1 confirmed verbatim match (`MATCH: True`)
  covering `0 findings`, `9226 blobs`, `3547 commits`, `36c52819..60f75fc8`, CI green including `gitleaks`, and
  `make compose-up MOCK=1` (all 6 containers healthy at `http://localhost:8080/autonomics/`, then `compose-down`).
- No export, push, network call, or compose command is executed by the agent; no code or doc outside the report is
  changed — met: `git -C /private/tmp/autonomics/autonomics/lanes/M5.42 diff 4abe978f --stat` empty; only untracked
  `docs/features/reports/M5.42.md` in main.
- Report notes owner source, not re-run by agent, and `gitleaks 8.30.1` via CI with no separate local run recorded —
  met: stated under `### Not re-run by the agent / gaps in the recorded note`; `.github/workflows/ci.yml:55` confirms
  `GITLEAKS_VERSION: "8.30.1"`; report also discloses missing repo-visibility wording, destination path, and image
  inspection note without over-claiming.
- No personal data, email, real name, home path, or secret appears in the report — met: `arg.lint_workflow_files`
  returned 0 findings, regex scans returned 0 hits, and `resources/redact.json` check (5 terms) returned 0 hits.
- Falsifier TASK pass checks every Done-when item and verifies report matches `make show ID=M5.42` verbatim without
  over-claiming — met: verified in this round (`MATCH: True`, no over-claim).
- `make check` then `make check-task` green — pending: `make check` in lane returned `check: GREEN`; `make check-task`
  runs on main after `make land`.
### Observations
- The draft report adds `## Owner evidence ...` between `## What changed` and `## Proof`, keeping all required sections
  from `docs/features/templates/report.md`.
- The brief's Diagnosis cites `docs/features/registry.yaml:8735`; `id: M5.42` is currently at line 8737 after other
  tasks started.
- The draft report's `## Falsifier (T1)` section is currently `pending`, to be updated with this round's verdict and
  experiment before `make end-task`.
### Not reviewed
- The owner's public export directory, GitHub CI run, and Docker Compose run were outside this checkout and not re-run
  (per the brief); `make check-task` runs after falsifier GO and `make land`.
