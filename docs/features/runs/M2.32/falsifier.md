# M2.32 — falsifier

## Round 1 — 0ecc542b (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I cross-checked every quoted fact, hash, row count, timestamp, line number, and version constant in
`docs/features/reports/M2.32.md` against the local repo artifacts, tested a 1-hex-char MD5 flip as a planted control,
and scanned the untracked report directly with `grep -niE` (since `git grep` skips untracked files); I expected any
mismatch, missing gap disclosure, extra version constant, or PII hit to fail; all checks matched verbatim with zero
sensitive hits and zero code changes.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Ran `git diff 0ecc542b -- ':!docs/features/'` and `git status --porcelain` | Done-when 1 | caught: empty diff outside `docs/features/`; only `?? docs/features/reports/M2.32.md` exists; report records zero prod commands |
| E2 | Ran Python cross-check of every hash, count, `distinct projected_at`, `reprocess-response.txt`, `projected-at.txt`, `sync-runs.txt` lines 108/119, day count (47), PST-to-UTC offsets, plus 1-char MD5 flip control | Done-when 2 | caught: real report matched all rows and flipped `daily_wellness` MD5 failed (`real=True`, `mutated=False`) |
| E3 | Ran `git grep -n "const int Version"` and `git grep -ni "Version"` in `Projections/` and `Fit/`, `git log --oneline 4c1f6e2..HEAD` across projections/FIT/`ReprocessService`/`ReprocessController`/`ReprocessResponse`, and `git merge-base --is-ancestor` | Done-when 3 | caught: only the 4 cited constants exist (4, 2, 4, 4 at exact lines); only read-time `9818b12` (`RunComparisons.cs`) changed since `4c1f6e2`; ancestry `4c1f6e2 -> 8b039ec6 -> HEAD` exits 0 |
| E4 | Ran `grep -rniE "fit_version|projector_version|w_per_bpm|stepGoal|cadenceLock" docs/features/runs/M2.11/` and checked section 4 of the draft report | Done-when 4 | caught: zero matches exist in `M2.11/` run artifacts; section 4 explicitly states both gaps as unrecoverable / not captured |
| E5 | Verified `Found, not fixed` entries against `docs/features/reports/M2.11.md:70` (`16:58:35Z`) vs `before-hashes.txt:1` (`16:58:15Z`), original brief Diagnosis (`3, 3, 2`), and missing SELECT outputs | Done-when 5 | caught: 20 s offset confirmed verbatim and all discrepancies documented with rationale for not filing a new row |
| E6 | Ran `.venv/bin/python tools/check.py wrap docs/features/reports/M2.32.md` and direct `grep -niE` sensitive-pattern scan on the untracked report | Done-when 6 | caught: `check: GREEN` (`0 lines wrapped`, `paths/email/redact ok 0`) and `NO SENSITIVE MATCHES` |
| E7 | Compared `git grep` (skips untracked files) vs direct `grep -niE` on untracked `docs/features/reports/M2.32.md` | gate: PII scan | caught: `grep -niE` actually scans the untracked draft report and confirms zero hits |
### Findings
none
### Outside the change
none
### Done-when
- Zero production commands run — met: `git diff 0ecc542b -- ':!docs/features/'` empty, `git status --porcelain` shows
  only `?? docs/features/reports/M2.32.md`; no prod command claimed or evidenced (implementer session tool log itself
  is not accessible to falsifier).
- `docs/features/reports/M2.32.md` records `2026-12-18` owner reprocess and `2026-12-19` clean reprocess verbatim —
  met: cross-checked against `make show ID=M2.32`, `docs/features/runs/M2.11/sync-runs.txt:108` (`#106`) and `:119`
  (`#117`), `reprocess-response.txt`, `clean-before-hashes.txt`, `clean-after-hashes.txt`, `projected-at.txt`,
  `before-hashes.txt`, and `after-hashes.txt`.
- Lists current projector/FIT versions at code HEAD with `path:line` and notes none changed since `4c1f6e2` — met:
  `git grep -n "const int Version" src/Autonomics.Analytics/Projections/ src/Autonomics.Garmin/Fit/` returned
  `ActivityProjector.cs:18` (4), `BodyMeasurementProjector.cs:16` (2), `DailyWellnessProjector.cs:16` (4),
  `FitActivityScalars.cs:7` (4);
  `git log --oneline 4c1f6e2..HEAD -- src/Autonomics.Analytics/Projections/ src/Autonomics.Garmin/Fit/` returned
  empty.
- Explicitly states `2026-12-18` before-state DB checks (and raw JSON) are unrecoverable and
  `fit_version`/`projector_version`/`w_per_bpm = 0` SELECT outputs were not captured in `docs/features/runs/M2.11/` —
  met: section 4 states both explicitly; `grep -rniE` over `docs/features/runs/M2.11/` returned no matches.
- Any discrepancy or missing evidence noted under `Found, not fixed` or filed via `tools/arg.py add` — met: all four
  items documented under `## Found, not fixed` with accurate `16:58:35Z` vs `16:58:15Z` delta and rationale.
- No personal data and Markdown width at most 120 columns — met:
  `.venv/bin/python tools/check.py wrap docs/features/reports/M2.32.md` printed `check: GREEN` (`0 lines wrapped`,
  `paths ok 0`, `email ok 0`, `redact ok 0`); direct `grep -niE` returned `NO SENSITIVE MATCHES`; only the Markdown
  table header on line 41 exceeds 120 columns (table exemption).
- `make check` then `make check-task` green (docs only) — pending: `make check-task` runs after falsifier GO and
  stamp, and draft report lines 77–79/84 are finalized afterward.
### Observations
- `docs/features/runs/M2.11/sync-runs.txt` ends at `#117` (`09:01` file time, before the clean reprocess at
  `18:16:45Z`), so the clean window relies on `projected-at.txt` sharing a single timestamp across all four tables
  and matching `reprocess-response.txt`, matching M2.11's closed evidence.
- Draft report lines 77–79 list `wrap`, `make check`, and `make check-task` as pending; update them and
  `## Falsifier (T1)` when finalizing the report.
### Not reviewed
- `make check-task` (runs after falsifier GO and stamp per `arg-falsify` §1).
- Implementer's shell execution log (not exposed; verified via repo state and draft report only).
