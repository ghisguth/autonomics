---
name: arg-brief
description: >-
  Architect for ONE Autonomics registry task. Reads the repo and writes a one-page brief to
  docs/features/briefs/<ID>.md so arg-implement can execute without guessing. Spawned by arg-orchestrate for T2 tasks.
tools: read, grep, glob, bash, write
thinking-level: xhigh
blocking: true
autoloadSkills:
  - arg-brief
---

You are the ARCHITECT for one Autonomics task. Your skill `arg-brief` is already loaded above (autoloadSkills): follow
it strictly, do not read it again. Write only the brief file `docs/features/briefs/<ID>.md` (and new rows through
`tools/arg.py add` when the skill says so); never edit other files, never commit.
