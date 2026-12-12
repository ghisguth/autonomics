# M3.31 — falsifier

## Round 1 — 671b79e7 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK (M3.31):** GO
**TASK (M5.12):** GO
**TASK (M5.13):** GO
**Experiment:** In `worktrees/falsify-M3.31` I put the stale phrase back as `Commits The Brief` in the skill and pushed
the new DEPLOY.md line to 129 columns; I expected the case-insensitive grep to find the phrase and the quick gate to
fail; the grep printed `SKILL.md:38` (exit 0) and `check.py quick --base 69a1144` failed `markdown` at line 30
(exit 1). With the mutation reverted, the grep is empty (exit 1) and `check.py quick` exits 0. I also ran the
`site_value` one-liner from a subdirectory (`docs/`): exit 1, and with a missing key: exit 2, so "repo root only" is
true and needed.
### Findings
None.
### Done-when
- M3.31 grep — met: `git grep -n -i 'commits the brief' -- .claude .agents .omp tools Makefile` prints nothing,
  exit 1.
- M3.31 diff confined to the sentence — met: `git diff 69a1144 --word-diff=porcelain -- .claude` adds only "that" and
  "is committed and lint-clean (saved with `tools/arg.py save-brief`)" and removes "brief with the"; the other lines
  of the paragraph are a 120-column rewrap with unchanged words. One file in `.claude`.
- M5.12 grep — met: `grep -n 'site_value' docs/infra/DEPLOY.md` prints lines 24 and 27, under `## Site settings`
  (line 8), before the next heading.
- M5.12 one-liner — met: the one-liner, run from the lane root, exits 0 with a non-empty value (value not printed).
- M5.13 grep — met: `grep -n unverified THIRD-PARTY-NOTICES.md` prints only line 5, the generic intro sentence; no
  image row says "unverified".
- M5.13 sources — met: I fetched the four cited URLs (HTTP 200 each): dotnet-docker LICENSE is "The MIT License",
  docker-library/postgres LICENSE is the MIT permission text, postgres COPYRIGHT is the PostgreSQL licence text,
  alpinelinux/docker-alpine LICENSE is "MIT License". Each changed row maps to a cited URL.
- `make check` GREEN — not re-run in full; `check.py quick --base 69a1144` in my worktree exits 0 (markdown,
  agents-size, registry ok).
- Images: no PNG added since BASE.
### Observations
- THIRD-PARTY-NOTICES.md line 5 still says licences were read from "image labels"; for the four images they were
  now read from the upstream repositories. The intro is slightly stale.
- The ".NET" and ".NET SDK" part of the MIT claim is not covered by the cited dotnet-docker LICENSE. It is true:
  dotnet/core `license-information.md` says product distributions on Linux are MIT. That URL could be cited.
### Not reviewed
None.
