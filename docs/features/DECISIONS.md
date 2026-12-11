# Workflow decisions and their reasons

Why the workflow is shaped this way. Read before proposing a process change (`arg-process`); a change appends a dated
entry here. Entries carried over from LetUsCook (LUC) and agent-replay-benchmark (ARB) keep their origin.

## Carried over
1. **Dispatch a brief, not an id** (LUC). An implementer given a bare id invented its own diagnosis and the review then
   audited the invention. `make start-task` refuses a task without a brief file.
2. **The committed file is the cache** (LUC). Model cost tracks the tokens read, so the expensive model gets the
   smallest input (a brief, a diff) and no session is kept warm; continuity lives in committed files.
3. **Capability removal beats instructions** (LUC). Opus architects and process owners run in plan mode or with
   read-only tools; "please delegate" failed, missing write tools did not.
4. **The implementer spawns the falsifier** (LUC). Review is not optional and its input stays bounded to a diff.
5. **An experiment, not an opinion** (ARB). A falsifier verdict names the change it made to try to break the claim; a
   review that only read green output is a NO-GO.
6. **Tiers** (ARB, 2026-11-29). T0 docs, T1 small fix, T2 full. The tier is a guess the gates check, so a wrong tier
   costs a re-run, never a missed defect; never take a lower tier than given.
7. **Judge only added lines; no warning level** (ARB). Old code is grandfathered, new code is clean, and an old problem
   on a line you touch is yours. A finding is FAIL or INFO.
8. **Every number comes from a command run in this run** (ARB, LUC). Reports quote outputs; "not measured" otherwise.
9. **The verdict lives on disk and quotes are machine-checked** (LUC). A compaction once turned a verdict into a
   paraphrase; `make end-task` checks report quotes against `falsifier.md`.
10. **One writer at a time** (ARB `.omp/config.yml`, 2026-11-27). A fixer spawned three children on a one-slot
    provider and stalled for seven hours; three LUC incidents were parallel agents on one tree.
11. **No process change in the session of the failure** (LUC). Governance commissioned minutes after an incident turned
    a three-file change into a five-hour task; the cool-down filters most of it.
12. **Add a rule, retire a rule; prefer a check** (LUC). A rule a model must remember is dropped after a compaction; a
    check is free.
13. **Run long things in the background, never poll** (ARB, LUC). Polling burns tokens and wakes agents for nothing.
14. **"Pre-existing" means reproduced at BASE in a worktree** (ARB).

## Autonomics (2026-12-08, bootstrap)
15. **Registry, briefs, reports and batch reviews are committed** (back from LUC). ARB kept them in `/tmp`, which lost
    every brief and report on reboot and left no history of why a task was shaped as it was.
16. **Falsifier before the expensive gate, with a TASK pass.** ARB removed its RESULT pass and relied on `check-task`
    plus re-run Done-when commands. Autonomics keeps that, and adds a TASK pass (is every Done-when item really met?)
    for T1 and T2 **before** `make check-task`, so minutes of gating are not spent on unfinished work.
17. **Resume the falsifier, do not re-spawn it.** Re-checks go to the same agent (Claude Code `SendMessage`,
    Antigravity `send_message`) so it keeps its context; `falsifier.md` keeps every round so a fresh agent (OMP) can
    read the history.
18. **Inert workflow paths.** Briefs, reports, run dirs, batch files and the registry never make the tree "dirty" for a
    gate, because they are written while the gates run; `make end-task` lints them before committing.
19. **Batch review replaces the referee.** `arg-review` writes the facts first, files findings as rows, proposes the
    next batch and gives CONTINUE / MILESTONE-DONE / ASK; the user approves. Agents never pick scope alone.
20. **No fixup commits** (private repo). Fixes are plain commits; autosquash, release notes and versions are dropped.
21. **Strictness profile.** `bootstrap` until M3.1 (tests-changed and C# tests-fail-at-base are INFO) so working code
    lands fast; `full` afterwards.
22. **`make check-batch` gates production.** A local deploy plus end-to-end tests and smoke requests through Traefik at
    the batch end; `make deploy-prod` refuses without its marker.
23. **The implementer spawns and resumes the falsifier itself in Claude Code** (smoke test, 2026-12-08). A Sonnet
    subagent with every tool spawned `arg-falsify`, then resumed it with `SendMessage`; the resumed falsifier still
    held a word from its first round, so the context survives. `Agent` takes no `name`, and `SendMessage` may be a
    deferred tool that is loaded with `ToolSearch` first. The orchestrator fallback is not needed.
24. **Milestones run one at a time** (user, 2026-12-08). The bootstrap opened M0-M4 together, which is not what a
    milestone means. Now: `done`, exactly one `open`, then `planned`; MILESTONE-DONE opens the next. A batch belongs to
    the open milestone and may pull tasks from any later one (`batch-add`), so a working slice is never held back by
    the milestone boundary.
25. **The user's word on scope is the approval; the tools carry it out** (user, 2026-12-08). An orchestrator refused to
    bring tasks into the batch, to unblock an answered task and to fix a dependency because no command existed and hand
    edits were forbidden. `arg.py` gained `batch-add`, `batch-remove`, `unblock`, `note` and `depends`; the batch cap
    counts only tasks not yet settled and is 40 (LetUsCook's); a cancelled dependency counts as met (LetUsCook's rule).
26. **Ported, not re-imagined** (user, 2026-12-08). Where LetUsCook or agent-replay-benchmark already tuned something
    (console output, harness agents, skills), Autonomics ports it and lists every deviation with a reason. A
    rule-by-rule audit of the harness port restored dropped rules (targeted tests per commit, stop every process,
    measured byte-identical claims, the Antigravity timeout rule, the falsifier worktree cleanup, two brief traps).

## Lanes (2026-12-09, arg-process)
27. **Up to two lanes: rebase inside the `land` command, never merge commits** (user, 2026-12-09). Two tasks may be in
    flight when `caps.lanes` is 2. This amends #10 to "one writer per tree". Only the main checkout writes the registry
    (under a lock, through one workflow root) and runs `land` (M4.11), `make check-task` and `make end-task`, one task
    at a time. A lane implements in its own worktree up to the falsifier stamp. `merge --no-ff` was rejected: the
    history check forbids merges, and every stamp check diffs against HEAD, so the other lane's files would read as
    "changed since the stamp". `land` rebases the lane's own unlanded branch, then fast-forwards main. It re-stamps
    without a new round only when the lane's patch-id is unchanged and the code main brought in is disjoint from the
    brief's Scope. Otherwise the falsifier runs one more round. `make check-task` on main gates the combined code. The
    M0.19 "flaked under concurrency" premise was wrong: the causes were a log line and a random trace id (M0.19, M0.20).
    M4.7 is settled the same day: `make order` follows `batches.tasks` among ready tasks, because the orchestrator,
    `make next` and `batch-add --next` already do. The rows are M4.7 and M4.9 (M3 exit, `milestone-exit`) in B001, then
    M4.10–M4.12 (L1–L3, backlog for B002), then a pilot whose task pair is chosen by rule.

## Three lanes (2026-12-10)
29. **Up to three lanes** (user, 2026-12-10). `caps.lanes` takes `1`, `2` or `3`, superseding the two-lane limit of
    #27; everything else in #27 holds: one writer per tree, main alone lands, gates and ends tasks one at a time, and
    `make check-task` queues on the `tests` lock. The Scope overlap rule holds pairwise across every running lane, and
    `make order` fills a step with up to three tasks whose Scopes are disjoint. The cap may be raised with a task in
    progress (a task started at `1` finishes in main; no lane lands while main has its uncommitted work); lowering it
    below the units in progress is refused. OMP may run lanes too (`.omp/config.yml`). The B002 pilot rule of #27 is
    no longer a precondition for lanes in B001.

## Forced lane start (2026-12-10, arg-process)
30. **`start --force '<reason>'`: the user may start a unit in a lane despite a Scope clash** (user, 2026-12-10,
    during B002). Cool-down exception: the rule was actively blocking work. `scope_clash` refuses a pair when either
    unit names an implicitly shared file, so M1.43 (wire contract) refused M3.10 (restore scripts, a `Makefile`
    recipe) and ten other ready tasks with disjoint files, leaving two lanes idle. The clash check is a prediction;
    `make land` is the guard: it rebases, exits `1` on a conflict and asks a `NEW ROUND` when main brought in code in
    the Scope or a shared file. So a forced clash costs rework, never an unreviewed merge, and the force lifts every
    clash, path overlaps included. Still refused under force, because `land` cannot catch them: no Scope (land's
    `NEW ROUND` test is empty), a manifest (`.venv` and `node_modules` are main's, symlinked), a left-over lane branch,
    and the start rules (ready, in the batch, briefed, dependencies done, a clean tree, the cap: raise it with
    `make set-cap`). Refused too: a blank reason, the flag at `caps.lanes` 1, and the flag with nothing to force, so a
    recorded force is never false. The reason is printed (`forced: ...`), appended as a `[date forced]` note on the
    task in its `task(<ID>): started` commit, and logged to `runs/<ID>/lanes.log`. Only the user's word: the
    orchestrator never forces on its own judgment. `make order` and `make next` keep planning without force. No
    `make start-task` pass-through yet: the `Makefile` is shared and a lane was open on it. Rule retired: "a clashing
    unit waits for a free lane". Now impossible: a forced start that leaves no record or skips land's guards.

## Analyzer suppressions and brief amendments (2026-12-09, arg-process)
28. **Mechanical ban on new C# analyzer suppressions (`cs-suppressions`), plus mid-batch brief amendments** (user,
    2026-12-09). M2.3, M2.5 and M2.6 each extended a `CA1034 = none` section in `.editorconfig` (M2.5 and M2.6 only
    widened the `[...]` header glob, adding no severity line), and the falsifier passed it because `csharp-style`
    permitted `.editorconfig` exemptions. Cool-down exception: the permissive rule and missing check were actively
    disrupting B001. Per #12 ("prefer a check"), `tools/check.py` now runs `cs-suppressions` in `QUICK_CHECKS`
    (`make check`, `make check-task`, `make check-batch`): it fails on any added or widened `.editorconfig` diagnostic
    suppression (with nested brace expansion), any weakened or dropped `error` rule, any nested `.editorconfig`
    `root = true`, any added `#pragma warning disable`, `[SuppressMessage]`, or `<NoWarn>` / analyzer-disabling
    project property. `tools/check.toml` pins `cs_suppressions_since` at `cd0ec44` so grandfathered B001 suppressions
    do not fail `make check-batch` while every subsequent change is strictly gated; narrowing or deleting an existing
    exemption stays green. Retired the old "`.editorconfig` → `#pragma`" ladder in `csharp-style` and `arg-implement`,
    added safety/gate-bypass rules (including real external API host defaults in code) to `arg-falsify`, and updated
    `arg-orchestrate` §1.1 so the orchestrator can spawn `arg-brief` to append a dated `## Amendment` section when
    directed by the user or required by a discovered defect.
