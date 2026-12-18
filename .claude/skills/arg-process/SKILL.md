---
name: arg-process
description: Change the Autonomics WORKFLOW itself — the skills, the agent definitions for Claude Code / Antigravity / Oh My Pi, the tiers, the check levels in tools/check.py, the registry shape or caps in tools/arg.py. Use when the user says the process is wrong, wants a new rule or check, or asks "how do I fix the workflow". NOT for implementing or planning tasks. Run in PLAN MODE on Opus.
---

# arg-process: change the machine, not run it

Run in **plan mode** on Opus. The user invokes this skill; it is never a subagent.

## 0. Which skill was the user looking for?

| They want to | Skill |
| :-- | :-- |
| change a skill, an agent definition, a tier, a check, the registry shape or a cap | **this one** |
| add, split or reprioritise **tasks**, plan the next batch | `arg-review` (or `tools/arg.py add`) |
| write the brief for one task | `arg-brief` |
| implement one task | `arg-implement` |
| review one task | `arg-falsify` |

If it is a task question, say so and stop. A reviewer that may also plan grows the backlog instead of the product.

## 1. The cool-down rule — check this first, every time

> **No process change in the same session as the failure that prompted it.**

If something just went wrong, the output of this skill is **one registry row** and nothing else:
```bash
.venv/bin/python tools/arg.py add --milestone M4 --kind process --tier T1 --title '<what failed, where>' --notes '<evidence>'
```
The next batch review decides it, with the batch in front of it. Most entries do not survive the wait; that is the
mechanism working.

**Exception:** a rule that is actively blocking work right now, or a check that is wrong and passing (a check that
cannot fail). Say which exception applies before you proceed.

## 2. Prefer a check, then a boundary, then prose
Before adding any instruction, work down this list and stop at the first hit:
1. **Can a check enforce it?** Then write the check in `tools/check.py` or `tools/arg.py check` and **delete the
   prose**. A rule a model must remember is dropped after a compaction; a rule the tooling enforces is free.
2. **Can the mistake recur cheaply?** Then let it. Governing a cheap, rare mistake costs more than the mistake.
3. **Is it expensive and uncatchable?** Then move a **role boundary** (one line: "the implementer never authors the
   check that judges it") instead of writing paragraphs.
Adding a rule to a skill or to `AGENTS.md` means retiring one: name the rule you remove. `AGENTS.md` stays under
24,000 bytes (Antigravity's rule-file limit), which `make check` enforces.

## 3. What you may change, and where it lives

| Change | File |
| :-- | :-- |
| a role's instructions | `.claude/skills/arg-*/SKILL.md` (Antigravity and OMP read the same files) |
| a subagent's definition | `.claude/agents/arg-*.md`, `.agents/agents/arg-*/agent.md`, `.omp/agents/arg-*.md` |
| OMP concurrency, recursion | `.omp/config.yml` |
| a mechanical check, a check level | `tools/check.py` (+ `tools/tests/test_check.py`), `tools/check.toml` (profile) |
| the registry shape, a cap, a command | `tools/arg.py` (+ `tools/tests/test_arg.py`), `docs/features/registry.yaml` header |
| a make target | `Makefile` (every `make <target>` named in docs must exist; `make check` verifies) |
| the operating manual and the reasons | `docs/features/README.md`, `docs/features/DECISIONS.md` |
| the summary every agent reads | `AGENTS.md` → "Agent workflow" |

## 4. Mirror every change across the three harnesses
A change to a subagent's behaviour lands in all three definitions in the same commit: Claude Code (`.claude/agents/`),
Antigravity (`.agents/agents/*/agent.md`, which alone carries the Antigravity mechanics: start guard, `send_message`,
timeouts) and Oh My Pi (`.omp/agents/`, `.omp/config.yml`). After any change under `.agents/`, check every `tools:`
name against the other agents (`agy plugin validate` checks only plugins, and `.agents/` is not one).

## 5. Any new or changed check must be red-proved before it lands
Seed the violation, show the check goes red, restore, show it goes green; the red case becomes a test in
`tools/tests/`. An unproved check is assumed vacuous: a check that cannot fail is worse than none, because it reads as
a guarantee.

## 6. Deliverable
A committed diff (`workflow:` or `tools:` subjects) with `make check` green, plus, in the commit message body or the
session's last message:
- which rule you retired, if you added one;
- the red proof for any check you touched;
- the dated decision and its reason, appended to `docs/features/DECISIONS.md`;
- **one sentence on what this makes impossible that was possible before.** If you cannot write it, the change is
  decoration and does not land.
When a unit is in progress on main as you commit, mark each of your commits with
`.venv/bin/python tools/arg.py aside <sha> --why 'arg-process: …'`; `make check` lists a missed one as `unscoped` and
`make end-task` refuses it (DECISIONS 73).
A plan file or a conclusion in chat is not a deliverable: decisions taken in chat and never written to the files that
enforce them are lost. Then stop. Do not also implement a task, and do not open a batch.
