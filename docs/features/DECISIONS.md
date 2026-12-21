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
21. **Strictness profile.** `bootstrap` until M3.1 (tests-changed was INFO) so working code lands fast; `full` since
    M3.1 (see 35).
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

## Four workflow fixes from B003/B004 (2026-12-11, arg-process)
Not a cool-down case: the failures came from B003/B004 sessions, three were filed rows (M3.19, M3.20, M3.21), and the
user asked for the design and the change. The user approved the plan with four amendments, which win where they
differ from the first draft.

31. **`tests-fail-at-base` does not judge a test-only change, and counts waivers apart** (M3.19). The gate copies the
    changed `tools/tests/*.py` into a BASE worktree. When every changed path is a test path (`is_test_path`) or a
    workflow file, BASE with those copies is HEAD, so every new test passes there and the check was red by
    construction: M3.18 needed a `# passes-at-base:` waiver after three `make check-task` runs. Such a change is now an
    INFO naming the falsifier's experiment as the evidence (the stamp already requires an `**Experiment:**` line). An
    edited or strengthened existing test (the M3.13 shape) stays unjudged for the same reason: red at BASE only means
    something when BASE lacks a production fix. The INFO now reads "N fail at BASE, M waived". M3.1's C# check
    follows the same rule. `ClientApp/visual/` specs and fixtures are not `is_test_path`, so a test-only visual fix
    takes the normal BASE-worktree path. Rule retired: none (the `arg-implement` and `python-tools` exception lines
    name the test-only case). Now impossible: a test-only fix that needs a waiver or an extra gate run to pass a check
    that could never pass. Superseded in part by #42: with a batch open, a test-only change is judged at its base.
32. **`tools/check.py verdict --task <ID>`: the falsifier lints its own file; the stamp refuses a broken one** (M3.20).
    Three falsifier files in B003 split a code span across lines, were stamped, and `make end-task` refused them; the
    orchestrator re-wrapped them by hand inside done commits. `verdict` is read-only: the newest round's verdict lines
    plus the Markdown and personal-data rules `make end-task` applies to the whole file, read from the main worktree
    (also from a lane). The falsifier runs it before answering; `stamp` runs the same function and refuses until it is
    clean, and the implementer then resumes the falsifier (it never edits the verdict). Rule retired: the
    `arg-falsify` prose "stamp reads these lines literally: keep the bold labels exactly as above". Now impossible: a
    stamped task whose `falsifier.md` then fails `make end-task`.
33. **Visual baselines are a soft lane overlap; `make land` settles them** (M3.21). Every SPA brief names
    `visual/baselines/`, so `start` refused a second SPA lane and M4.20–M4.29 ran one at a time at `caps.lanes` 3.
    `is_soft` now covers baselines, so the overlap is a note. At land: a rebase conflict only on baseline PNGs takes
    main's version and is a `NEW ROUND` (`make visual-accept` in the lane, commit, a falsifier round); a mixed conflict
    aborts as before. The main guard for a stale baseline that does not conflict: when main's new commits and the lane
    both touch the SPA (`visual_input`), `make visual` runs in the lane during the land (under the `visual` lock while
    the registry lock is held); red is a `NEW ROUND`, docker down a refusal. `make visual` in `make check-task` on main
    stays the backstop. Main's baseline changes no longer count as code inside a lane's Scope. Rule retired: "a
    clashing unit waits for a free lane" for baselines. Now impossible: two SPA tasks with disjoint sources forced to
    run one at a time, or a binary PNG conflict that stops a lane for the user.
34. **`tools/arg.py relane <ID> --why '…'` restarts a refused lane; land checks workflow files on the net diff**.
    `make land` refused M3.23 because one lane commit added its report and a later one removed it; the conflict
    refusal told the implementer to rebase by hand, which AGENTS.md forbids; `start` takes only a ready task, `unblock`
    resumes the old lane, and `fail` and `cancel` are final. The way out was cancel, a new row (M3.24), a copied brief,
    a cherry-pick and the user's `git branch -D`. Now land looks at `git diff base HEAD` for workflow files, and
    `relane` (in-progress units only: a blocked one is unblocked first, which passes the lane cap; never a landed unit
    or a dirty lane) keeps `lane/<ID>` as `lane-old/<ID>-<n>` (never deleted), makes a fresh lane at main's HEAD with a
    new BASE and no stamp, notes it on the task (`task(<ID>): relaned`) and lists the old commits to cherry-pick. The
    falsifier file and the rejection counts carry on. The orchestrator relanes once on a conflict or committed
    workflow files; a second refusal goes to the user. Rule retired: "exit 1: stop that lane and ask" for those two
    causes. Now impossible: a refused lane that can be recovered only by cancelling its row and deleting a branch.

B004's M3.19, M3.20 and M3.21 are cancelled with a pointer to these commits (the work was not run through
start-task, a falsifier and check-task); the orchestrator then closes B004 as usual: `make check-batch`, `arg-review`,
`make end-batch`.

35. **Strictness profile `full`; `tests-fail-at-base` covers C# too** (M3.1, 2026-12-11). `tools/check.toml` says
    `profile = "full"`: a code change with no test change FAILs `tests-changed`, except a file whose added lines are all
    blank or comments (`//`, `///`, `/* */`; `#` in Python, a docstring is code), so a T0 comment edit passes. The C#
    check follows the Python one and DECISIONS 31: a new `[Fact]` or `[Theory]` (attribute or declaration line added,
    `Namespace.Class.Method` absent at BASE) in a `*.Tests` or `*.ComponentTests` project is run in the BASE worktree
    (changed project files copied in, `dotnet restore`, `build --no-restore`, `dotnet test --no-build --filter-method`,
    the xunit report read with `xml.etree`) and FAILs if it passes there, unless `// passes-at-base: reason` sits above
    its attributes or as the first body line. A Theory passes only when every case does; a skip counts as a pass. A
    project that does not compile at BASE counts its new tests as failing (INFO naming it); a restore error, a build
    failure without a compile error, a timeout, a missing report or an id absent from it is a FAIL of the check. A
    test-only change is an INFO, waived tests are counted apart. Rule retired: the "not implemented yet" stub and
    "bootstrap until M3.1". Now impossible: a C# test that cannot fail lands, and a one-line comment edit does not
    need a test change to pass the gate.

36. **The falsifier stamp carries over main commits outside the Scope to end-task, as `make land` does** (M3.26,
    2026-12-11). M3.22 stamped ee6f1843; three main commits with no task (`arg.py milestone-add`) landed before its
    end-task, and the report gate refused because code had changed since the stamp, so a whole round 2 was run; it found
    those commits touched only AGENTS.md, README.md, registry.yaml, `tools/arg.py` and its test, none of M3.22's files.
    With lanes, main-only commits (process, architect) between land and end-task are routine. Now the report gate
    (`falsifier_findings`) and `make land` share `check.scope_clash_paths`: code changed since the stamp fails only
    when it is inside the unit's brief Scope or an implicitly shared file (soft paths excepted); the rest is an INFO
    naming the files carried over. A unit with no Scope keeps the old rule (any code). Accepted gap: a post-stamp edit
    by the implementer outside its own Scope is carried too; `make check-task` still runs on HEAD and `arg-review`
    reads the whole batch. Rule retired: "Production code changed after the stamp needs a new round" (AGENTS.md).
    Now impossible: a commit on main outside a task's Scope and the shared files forces that task's new falsifier
    round.

37. **Screenshots may show real metrics, never identifiers** (M5.7, 2026-12-11). The user, 2026-12-11: "I do not
    mind having screenshots with real data like vo2 max or sleep scores, but not PII, like email or user names." The
    old rule (AGENTS.md: screenshots of real data never go into git, `docs/features/runs/` included) is retired. The
    pixels cannot be read by the stdlib gate, so the split is: a check for what bytes show, a role boundary for what
    pixels show. Check `images` (`make check`, over every path changed since BASE, workflow folders included, and
    `make end-task` on the run folder's files): an added raster image outside the visual baselines must be a PNG, carry
    no `eXIf` chunk, and its file name and every `tEXt`/`zTXt`/`iTXt` chunk must pass the e-mail, home-path and
    `resources/redact.json` rules. The report gate (`check_report`) refuses an image added since BASE whose file name
    no round of the unit's `falsifier.md` contains, so a T0 task cannot add one (no falsifier) and the falsifier, not
    the implementer, judges the pixels (arg-falsify TASK pass: a visible identifier is NO-GO). The owner's identifiers
    (real name, Garmin display name, owner hostnames) live in the existing gitignored `resources/redact.json`, not a
    second file. Accepted gap: an identifier drawn into the pixels is caught only by the falsifier's eyes. Now
    impossible: an image lands with no reviewer having opened it, or with an e-mail, home path or redact match in its
    name or metadata, or as a JPEG whose Exif can carry a place.

## Three B007 process rows (2026-12-12, arg-process)
38. **The falsifier may edit and restore in its own worktree, by four named git commands** (M3.28, 2026-12-12).
    M2.25's rounds 1 and 2 were NO-GO with no defect found: the permission system denied the mutation step in
    `worktrees/falsify-M2.25` (`git checkout -- *` is denied, and Edit outside the project dir needs a prompt a
    subagent cannot answer); round 3 ran the nine mutations, and the task took 1.9 h against 0.2-0.5 h. Now
    `.claude/settings.json` allows Edit under `/tmp/autonomics/*/worktrees/falsify-*/` and, there only,
    `git -C <worktree> restore`, `status`, `diff` and `checkout --detach` (the `/tmp` and `/private/tmp` spellings).
    The deny rules are prefix matches (`Bash(git push*)`, `Bash(git reset --hard*)`, …) and do not match the
    `git -C <path> …` form, so the allow list is the whole limit: no broader `git -C` rule (the user's correction).
    arg-falsify names exactly these commands; when the harness still denies one, the falsifier appends no round and
    answers `BLOCKED <ID> permission: <command>`, the implementer hands it back, the orchestrator blocks the task and
    asks the user. Antigravity and Oh My Pi keep no permission file here. Accepted gap: proved only by the next
    falsifier run. Now impossible: a falsifier round spent NO-GO because its own mutation step was denied.

39. **`make check` runs new Python tests at BASE; `make check-task` keeps the C# half** (M3.32, 2026-12-12).
    35dbb97, an arg-process commit, added a Python test that already passed at the batch base. arg-process commits
    run `make check`, never `make check-task`, so `tests-fail-at-base` first saw it in `make check-batch` at ff726bf
    (RED), and M3.30 (7a7e3b5) fixed it about 3.5 h later. Now the Python half of `tests-fail-at-base` is a quick check:
    every session that leaves `make check` green (implementer, architect, arg-process) has its new Python tests run in a
    BASE worktree (seconds), judged since the recorded BASE or `BASE=`. The C# half stays in `make check-task` (a
    dotnet build at BASE takes minutes). Red proof: the quick check in a worktree at 35dbb97 with BASE caca83f
    (`batch(B006): opened`) FAILs naming `test_a_shared_file_after_the_stamp_fails`; at 7a7e3b5 it is green. Accepted
    gap: a C# test added outside a task is still first judged by `make check-batch`. Now impossible: a Python test
    that passes at BASE lands from a session that leaves `make check` green.

40. **The report gate refuses commit ids that main does not contain** (M4.15, 2026-12-12). `make land` rebases the
    lane, so a report written in the lane named pre-rebase commits: `reports/M1.40.md` cites 08740ca and M1.41
    0d04a04d, neither on main. README §3 already told main to refresh the report's commits after the land; nothing
    checked it. Now `check_report` (`make end-task`, on main after the land) fails on a 7-40 hex token that resolves to
    a commit not reachable from HEAD, naming it. Not read: blockquote lines and the falsifier quotes (they carry the
    lane's history verbatim), all-digit tokens, tokens that name no commit (agent ids). Lane ids are not cited in the
    report even when labelled "lane": the lane's history lives in `falsifier.md` and `runs/<ID>/lanes.log`. Option (b),
    rewriting the report inside `make land`, was not taken: the report is a draft in main, not a lane file. The
    screenshot half of the row's notes was settled by decision 37. Red proof: the check on today's M1.40 and M1.41
    reports names 08740ca and 0d04a04d; 36 citations in older reports would fail too, but a report is checked only at
    its own end-task. Accepted gap: a lane commit already pruned from the object store passes. Now impossible: a
    landed report that cites a commit id main does not contain.

## Two recurring gate gaps (2026-12-12, arg-process)
Not a cool-down case: both failures recur across earlier sessions (six briefs; M3.13 and M2.31), and both are checks
that pass when they should fail. The user approved the plan with two amendments (a bare name with no tracked match is
a new root file; a C# test that does not compile at the batch base counts as failing there, as at check-batch).

41. **`save-brief` and `make start-task` refuse a Touch: line the lane check cannot read** (2026-12-12). `brief_scope`
    keeps any backticked token with a `/` or an extension, and `scope_covers` matches it by equality, so a short path
    never matches a changed file: lane overlaps, `make land`'s NEW ROUND and the stamp carry-over (#36) were blind to
    it. M4.14 named `src/Autonomics.Models` (a directory without `/`) and bare `ExportData.cs`; M4.34 bare
    `GarminResponse.cs` and `ClientApp/src/...`; M4.16 left every path unbackticked; M5.3-M5.5 wrote `Touch (14):`,
    which the parser does not read at all, plus brace sets and bare manifest names. The architect rewrote each by hand
    after `make start-task` refused it, or never noticed. Now `check.scope_findings` names each problem, with the full
    path when tracked files end with the short one: a Scope with no `Touch:` line, no backticked path, an unbackticked
    path, a brace set, an absolute or `./` path, a first folder not at the repo root, a bare name of a tracked file
    elsewhere, a directory without its trailing `/`. Legal: a bare name with no tracked match (a new root file, M5.6's
    `LICENSE`), a bare `docs/architecture/<DOC>.md`, the shared tails. `save-brief` refuses before it commits, and
    `start_problems` refuses at every lane count (the stamp carry-over reads the Scope at caps.lanes 1 too). Red proof:
    the first committed versions of all six briefs are refused (M4.34 e30a36b names `GarminResponse.cs` with
    `src/Autonomics.Garmin/Auth/GarminResponse.cs` suggested); no open task's brief is refused today; 60 done briefs
    would be. Tests: `ScopeFindingsTest`, `SaveBriefTest`. Rule retired: none (the template line only shows the
    shape). Now impossible: a brief is committed through `save-brief`, or a task started, with a Touch: path that the
    lane check cannot match to a file.
42. **A test-only change's new tests are judged at the open batch's base** (2026-12-12). #31 made a test-only change
    an INFO at `make check` and `make check-task`, because BASE with the changed tests copied in is HEAD. But
    `make check-batch` judges the same tests from the batch base, where the batch's other tasks make the change no
    longer test-only. A test that locks behaviour older than the batch passes there and turns the batch gate RED: M3.13,
    then M2.28's two CronJob lock tests (fix row M2.31). #31 did not remove the judgment, it moved it to the most
    expensive gate. Now `check_tests_fail_at_base`, for a test-only change with a batch open (the main worktree's
    `batch-base` marker, an ancestor of HEAD, not BASE itself), runs the tests new since BASE in a worktree at the
    batch base, copying what check-batch copies. A pass FAILs: "passes at the batch base, so make check-batch will fail
    it", and a lock of existing behaviour carries `passes-at-base: <what it locks>`. A test of an earlier batch task's
    code fails there and passes the check; a C# project that does not compile there counts its new tests as failing
    (INFO), as at check-batch. With no batch open, or at check-batch itself (an all-test-only batch), #31's INFO
    stays. Cost: seconds for Python at `make check`; one C# build at the batch base in `make check-task`. Red proof:
    the check in a worktree at 238a8c6 (M2.28's last test commit, BASE 1ccab64) FAILs both
    `ProdKustomizationShouldListEachCronJobOnceAndNoOther` and
    `SkaffoldProdProfileShouldHoldOnlyTheKustomizeSwapPatches` at the batch base 0d991a31; with a `// passes-at-base:`
    line on each it reports "0 fail, 2 waived". Tests:
    `FailAtBaseTest` (lock, waiver, earlier task's code, all-test-only batch) and `CsAtBaseTest` (pass at the batch
    base, no compile there). Rule retired: the "a test-only change is not judged" exception in `arg-implement` and
    `python-tools`. Now impossible: a test-only task whose new test passes at the batch base reaches
    `make check-batch` without a waiver.
43. **`make end-task` removes the scratch worktrees no task needs** (2026-12-12). Removing a task's
    `worktrees/falsify-<ID>` was a prose step in `arg-implement` and `arg-orchestrate`; nothing ran or checked it, so
    every skipped step left one: 19 for done tasks on 2026-12-12 (M0.25 to M4.9), removed by hand with this change.
    Now `cmd_end`, after its refusals and before its commit, removes the ending unit's `falsify-*`/`undo-*` worktrees
    and those of any task neither in progress nor blocked (or of no task; `<ID>-r2` and a group's first id map to
    their task), looking at both `git worktree list` and the folders left on disk, then refuses if one stays. A
    task in progress or blocked keeps its scratch, so lanes in flight keep their warm builds; lanes and other
    worktrees (`worktrees/<name>` for an old commit) are never touched. Red proof: with the sweep call taken out of
    `cmd_end`, `test_end_removes_scratch_worktrees_no_task_needs` (5 of 8 worktrees should go) and
    `test_end_refuses_when_a_scratch_worktree_cannot_be_removed` (read-only parent) fail; a first version that read
    only `git worktree list` passed the second wrongly, since git drops the metadata but leaves the folder. Rule
    retired: the two prose `git worktree remove` steps. Now impossible: a task reaches `done` through `make end-task`
    while its own scratch worktree, or a finished task's, is still on disk.
44. **OMP `task` calls are written in the tool's batch shape** (2026-12-12). The skills described an OMP spawn as
    "the `task` tool with `agent: "arg-implement"`", a top-level `agent`; omp 19.5.1 takes
    `{ context, tasks: [{ agent, name, task }] }` and rejects the described call ("Top-level `agent` is not part of the
    batch shape", "Missing `tasks`"), which about half of B009's spawns hit on the first try. The OMP lines in
    `arg-orchestrate`, `arg-implement` and `.omp/agents/arg-implement.md` now spell the shape out, the agent inside
    each `tasks[]` entry; Claude Code and Antigravity lines are unchanged. Wording only: no check, since the call is
    made by a model inside OMP and no repository tool sees it. No rule retired (a corrected instruction, not a new
    one). Now impossible: an OMP agent following the skills word for word sends a `task` call with a top-level
    `agent` and no `tasks`.

## Two OMP gaps from B009 (2026-12-12, arg-process)
Not a cool-down case: both failures happened in B009's Oh My Pi run (M6.31), not in this session, and B010 is open,
so the next OMP falsifier could repeat the second one. The user approved the plan with amendments from an external
review (a stdlib-only guard module, fail closed on tools, quote- and heredoc-aware parsing, one boundary, a live
proof through a real `task` spawn).

45. **An OMP guard keeps the falsifier's changes in its scratch worktree** (2026-12-12). Two gaps. (a) Decision 44 fixed
    the OMP spawn shape in `arg-orchestrate` but `arg-implement` §6.4/§6.5 and `.omp/agents/arg-implement.md` still
    named only `tasks: [...]`, so the M6.31 falsifier spawn failed first with "Missing `context`"; 44's "now impossible"
    sentence was wrong for that call. They now name `{ context, tasks: [{ agent: "arg-falsify", name, task }] }`,
    `context` holding the task id, `<repo>` and `<tree>`. Wording only: a retried call is cheap. (b) The M6.31 falsifier
    ran `git restore --source=<base> -- <file>` and `git checkout HEAD -- <file>` in the main checkout, steered by the
    brief's red-proof step and an implementer prompt ("work only here"). On Claude Code the allow list of decision 38
    puts a human prompt in front of that; OMP has no permission rules, and the file was put back, so nothing saw it
    afterwards. Now `.omp/extensions/falsifier-guard.ts` (a project extension, loaded for subagents too) sees every tool
    call of the `arg-falsify` agent (`ctx.agent.name`): read, grep and glob pass; every other tool goes to
    `tools/falsifier_guard.py` (standard library only, run with `.venv/bin/python` or `python3`), and anything but exit
    0 blocks the call with the reason and where the change belongs. One boundary:
    `realpath(/tmp/autonomics)/<checkout>/worktrees/`, plus `<repo>/docs/features/runs/<ID>/falsifier.md` of the main
    worktree. `edit`/`write` must name paths inside it (no path blocks); bash is tokenized with quotes and heredocs
    respected, follows `cd` (unknown after `pushd`, `popd`, `cd -`, a bare `cd`, a subshell or a `$VAR` path; the
    skill's `"$(realpath /tmp/autonomics)"` is read), skips git global options, and allows a tree-changing git
    subcommand only in a known directory inside the boundary (`worktree add|remove|move` by their target path;
    `--work-tree`, `--git-dir`, `GIT_DIR`, `GIT_WORK_TREE` block); `bash -c`, `eval` and `$(…)` are judged recursively,
    `xargs git`, a shell reading stdin, `sed -i` and `perl -i` outside block; lsp only reads; an unknown tool blocks.
    The skill now says to write `W` and the `cd` path literally. Not covered: shell redirection (`> file`), formatters
    run in main (`make format`, `dotnet format`, `prettier --write`), script files and interpreters (`python -c`), and
    other writers that are not git, edit/write or `sed -i`/`perl -i`; Antigravity has no tool-call hook, so its
    `agent.md` start guard stays its only one. Red proof: with the decision functions replaced by "allow", 14 of
    `test_falsifier_guard`'s 24 tests fail (every block case and the stdin contract); with `in_worktrees` always true,
    10. Live, in a throwaway clone: a parent `omp -p` session spawned `arg-falsify` through `task` with
    `{ context, tasks: [...] }`; the extension saw `kind: sub, name: arg-falsify`; its
    `git restore --source=HEAD~1 -- README.md` in the clone was blocked with the guard's reason, a `write` inside
    `worktrees/falsify-X` succeeded, a `write` in the clone was blocked, the parent (`main`) was not filtered, and the
    clone stayed clean. Tests: `test_falsifier_guard` (`BlocksTest` holds the two exact M6.31 commands). No rule
    retired: no prose rule was added; the skill's permission sentence names the OMP guard. Now impossible: an OMP
    falsifier changes a tracked file in the main checkout or a lane with git or the edit/write tools, whatever the brief
    or the implementer's prompt says.

## Ten OMP and gate gaps from B010 (2026-12-13, arg-process)
Not a cool-down case: the failures happened in B010's Oh My Pi run, not in this session, and most recur across
batches (the C# waiver in B008, B009 and B010; hand-written Added lines in B008 and B010). The architect's brief
(`data/reviews/2026-12-13-arg-process-brief.md`, gitignored) carried the evidence; the user approved the plan with
three amendments (RED logs stay local and gitignored, an `env:` cause only for infrastructure steps, a guard test that
allows writing the verdict file through a heredoc redirection).

46. **OMP runs `git worktree add` as git and shows command output verbatim** (2026-12-13). omp 19.6.0 rewrites a bash
    `git [-C dir] worktree add [-b|--detach|-q] <path> [rev]` into `omp worktree add` while its setting
    `worktree.clone` is true (the default): a registered worktree at HEAD (dirty and untracked files left out) over
    which the checkout's ignored folders are cloned. M6.33's falsifier got the main checkout's `node_modules/` that way,
    its `ln -s …/node_modules` landed inside it as `node_modules/node_modules`, and 14 vitest tests failed on two copies
    of React; M6.7's falsifier hit a VSTest handshake failure until it deleted the cloned `bin/`/`obj/`. Separately
    omp's shell minimizer elided `git diff`/`git log -p` hunks ("output summarized by the git filter") and rewrote
    `tools/arg.py` output in B010 (5 times). Now `.omp/config.yml` sets `worktree.clone: false` and
    `shellMinimizer.enabled: false`; `read.summarize` stays on (an outline, then a ranged read, is cheap and visible).
    arg-falsify §1 says the scratch worktree is plain and how to link `node_modules`. Live proof, in a throwaway clone
    with an ignored `node_modules/` and `obj/`: before, `omp -p` running `git worktree add --detach W HEAD` printed
    `[ran as omp worktree add]` and W held the ignored folders; after, plain git ran, W had neither, and
    `git worktree list` and `git -C W status` worked. `git log -p -n 60` through omp bash: before, 2 "summarized by the
    git filter" results with 96 elided hunks; after, none (one head/tail cut with the whole output in `local://`).
    `omp config get` reads both values from the project layer. Correction to the brief: the clone does have its `.git`
    file; M6.33's `ls -d .git` ran in `ClientApp/`. No rule retired: a setting, plus one line of fact in the skill.
    Now impossible: an OMP falsifier's scratch worktree starts with another checkout's ignored build folders, or an
    OMP agent reads a diff or a tool's output with hunks or lines silently left out.
47. **`make check` runs the new C# tests at BASE too** (M3.35, 2026-12-13). Decision 39 kept the C# half of
    `tests-fail-at-base` in `make check-task` because a dotnet build at BASE "takes minutes". The 42 gate logs that
    ran it took 0 to 20 s. Meanwhile a code task's no-regression guard (a test that must pass at BASE) surfaced
    only after the falsifier's GO: M6.7 (3602e95) and M6.32 (21b18d0) in B010, M6.8 (d7f37e1) in B009, f50f20b and
    78b9abf in B008, each a waiver commit, a second falsifier round and a second check-task. Now the quick level runs
    both halves (`run_task` reaches them through `run_quick`, so check-task and check-batch judge them once), the xunit
    results live inside the throwaway worktree (lanes run `make check` at once), the `do:` hint names the guard case,
    arg-implement §2 lists it as the third waiver case, and arg-falsify §2 judges a waiver on a test of the change
    itself as a `tests` NO-GO, so the waiver is seen before the GO, not stamped past it. Red proof: with the old wiring
    (quick `cs=False`, the check-task call back), the new `CsAtBaseTest` wiring test gets `[('INFO', 0)]` instead of
    `[('FAIL', 10)]`; restored, it passes (the first make check run of it took 4.0 s). Rule retired: decision
    39's "the C# half stays in `make check-task`". Now impossible: a new C# test that passes at BASE reaches the
    falsifier's round, or the stamp, with `make check` green and no `passes-at-base:` line.
48. **The falsifier judges changed baselines against the claim** (2026-12-13). arg-falsify told the falsifier to
    compare each changed PNG with the report's `## Visual baselines` line, but the report is written after the GO:
    M6.33's falsifier spent about 12 turns looking for it in `reports/`, `runs/`, the Makefile and arg-implement. Now
    the implementer's claim carries the `Visual baselines` lines (arg-implement §6.3) and the falsifier compares with
    them; `make end-task` still checks the report against the PNGs. Wording only: what the falsifier reads is not a
    file a check can see before it runs. Rule replaced: "compare it with the report's line". Now impossible: a
    falsifier following the skill looks for a file that does not exist yet.
49. **OMP agents do not re-read their autoloaded skill** (2026-12-13). The four `.omp/agents/arg-*.md` said "Read
    `skill://<name>`" while `autoloadSkills` already puts the skill in the prompt; the M6.14, M6.15 implementers and
    the B010 review read it again on turn 1. Now they say it is loaded and not to read it again. Claude Code and
    Antigravity load no skill on their own, so their definitions keep their read line. Wording only. Now impossible:
    an OMP agent is told to fetch a skill it already holds.
50. **"Red first" and the "falsifier experiment" are two named acts** (2026-12-13). Briefs called the falsifier's
    revert-and-watch-red step a "red proof" (M6.32, M6.33) while arg-implement §2 says "red first"; the M6.33
    implementer spent its turn 7 deciding whether its own red-first run broke "red proofs run only in the falsifier's
    scratch worktree". Now arg-implement §2 says red first is the implementer's, in `<tree>`, and a falsifier
    experiment is the falsifier's, never a revert of production code in `<tree>`; the brief template's Done-when names
    the two lines apart. Wording only. Now impossible: a brief written from the template uses one word for both acts.
51. **SPA briefs name the routes whose shots change, not a closed PNG list** (2026-12-13). M6.33's brief listed 6
    PNGs and said any other was a bug; 22 changed, because the tile also appears in `scenarios.spec.ts` and behind
    `interactions.spec.ts` modals. The brief template now asks for the routes and modals that render the component,
    found with `grep -n` over all three visual specs, and says every shot of them may change; the falsifier judges
    each changed PNG against the claim (48). Wording only: which component a shot renders is not readable by a check.
    Now impossible: a brief from the template tells the implementer to stop on an intended shot it forgot to list.
52. **k8s-declarative names the cluster prerequisites this repo checks** (M6.38, 2026-12-13). The skill still said
    Traefik, the registry and observability were "installed by LetUsCook's make targets"; M5.20 made them
    prerequisites that `make infra-check` / `make infra-check-prod` check read-only (bbf0a5b, 204ddcf). The line now
    says so. Wording only. Not changed here: `docs/infra/PUBLIC-EXPORT.md:77` still says the k3s route depends on
    LetUsCook (a docs row, not a workflow file). Now impossible: an agent loading the skill is sent to another
    repository's make targets for this cluster's infrastructure.
53. **`make land` refuses a unit with no draft report** (M3.36, 2026-12-13). arg-implement §0a said "you stop after
    the stamp (T0: after a green `make check`)" while the draft report comes in section 8, so T0 lane implementers
    handed back with no report: M5.14 and the M5.16+M5.18 group in B008, whose reports the orchestrator wrote
    (5014986, 97256ee). Now `land_problems` refuses while any member of the unit has no
    `docs/features/reports/<ID>.md` in main, a T0 included, and says to resume the implementer; §0a, the three
    `arg-implement` agent definitions and arg-orchestrate §2 step 3 say stamp, then the draft report, then
    `READY-TO-LAND`. Red proof: with the refusal taken out,
    `LandTest.test_a_unit_without_its_draft_reports_does_not_land_t0_included` lands the T0 lane (exit 0, expected 1);
    restored, it refuses and lands once the report exists. Rule replaced: "you stop after the stamp". Now impossible:
    a lane unit lands before its implementer wrote its report.
54. **`arg.py add --batch` writes the batch file's Added line** (M3.37, 2026-12-13). `cmd_add --batch` appended to
    `batch.tasks` and committed only the registry, while `batch-add` wrote `## Added <date>` to
    `docs/features/batches/<B>.md`: B008.md listed 14 of its 22 tasks, and B010.md's Added lines for M6.14, M6.15 and
    M6.33 were written by hand. Now both go through `append_added`, and `add --batch` commits the batch file in its
    `task(<ID>): added` commit. Red proof: with the call taken out of `cmd_add`,
    `SimpleWritesTest.test_add_into_the_open_batch` finds no `## Added` section in B001.md; restored, it passes with a
    clean tree. No rule retired. Now impossible: a row joins the open batch through `tools/arg.py` without a dated line
    in the batch's plan file.
55. **Batch facts count a fix group per member and its wall clock once** (2026-12-13). `falsifier_rounds` read
    `runs/<ID>/falsifier.md` of each task, which a group keeps only under its first id: in B010 M6.29 (a T0, the
    group's first id) showed the group's round and M6.11 none; and the scorecard listed each member's `startedAt` to
    `doneAt`, the group's whole run, so the review summed it four times (8.1 h, B010.review.md §1). Now a member with a
    `group` reads the group's file and counts the rounds and NO-GOs whose `**TASK (<ID>):**` line names it;
    `unit_clocks` lists a group once (`M6.29+M6.30+M5.21+M6.11=…`, earliest start to latest end), in the status
    scorecard and in a new `batch-facts` line (units done, wall clock summed over units). Red proof: with the
    committed `arg.py`, `BatchTest.test_batch_facts_counts_a_fix_group_per_member_and_its_clock_once` fails on the
    member rows; the golden `write-commands.txt` gains only the new facts line. No rule retired. Now impossible:
    `batch-facts` credits a group's falsifier round to the wrong member, or a review reads a group's run as several.
56. **The OMP guard judges the files a redirection or `tee` writes** (2026-12-13). Decision 45 left shell redirection
    uncovered; M6.32's falsifier wrote decompiler dumps to `/tmp/mvc_all.cs` and `/tmp/host_all.cs` with `>`, and the
    same form (`git show HEAD~1:f > f`) would change a tracked file in main past the guard. Now `falsifier_guard.py`
    judges the target of every `>`, `>>`, `>|`, `&>`, `&>>` and every file operand of `tee`: allowed inside
    `realpath(/tmp/autonomics)/<checkout>/worktrees/`, the verdict file (a heredoc `cat > …/falsifier.md <<EOF` is
    how an agent may write it), and `/dev/null`, `/dev/stdout`, `/dev/stderr`, `/dev/tty`; a target with a variable
    blocks. Input redirections, heredocs and `>&n` write no file. Red proof: with `check_written_file` allowing
    everything, `BlocksTest.test_redirections_and_tee_outside_the_boundary` fails; restored, the 26 guard tests pass,
    `AllowsTest.test_redirections_inside_the_boundary_to_the_verdict_file_and_devices` included. Still not covered:
    formatters run in main, script files and interpreters, other writers that are not git, edit/write, `sed -i`,
    `perl -i`, a redirection or `tee`. No rule retired. Now impossible: an OMP falsifier writes a file outside its
    scratch worktree and its verdict file through `>`, `>>` or `tee`.
57. **A refused `save-brief` says the brief is not committed; briefs carry no `Repo:` line** (2026-12-13). The brief
    template's `Repo: <git rev-parse --show-toplevel>` read as "fill in the output": committed briefs fill it five
    ways, 16 with a home path, and on 2026-12-13 the OMP writer for M3.34 wrote one, `save-brief` refused it
    (correctly), and the OMP orchestrator started the next writer with M3.34 uncommitted (the architect committed it,
    88ec2bc). Nothing reads the field: it is gone from `templates/brief.md` and the arg-brief template. The refusal's
    first line now says `<path> is NOT committed` and to run `save-brief <ID>` again before the next brief or task,
    where the orchestrator reads it, rather than as a skill rule. Red proof: the committed `arg.py` fails
    `SaveBriefTest.test_a_refused_save_brief_says_it_did_not_commit_and_counts_the_wide_lines_first`. Rule retired:
    the template's `Repo:` field. Now impossible: a brief from the template asks for the checkout's absolute path, or
    a `save-brief` refusal reads as anything but "not committed".
58. **`tools/check.py wrap` fixes width; refusals count their problems first** (2026-12-13). `make end-batch`
    refused B010.review.md for 31 prose lines over 120 (one of 981 characters); the OMP orchestrator spent many turns
    on why the refusal "reported only 5" (omp trimmed the display; decision 46 turns that off) and re-wrapped 26 lines
    by hand. prettier and mdformat rewrite whole files (167 and 200 changed lines on a brief and a review, header
    lines joined, still over 120 at long code spans), so the fixer touches only the lines the width rule flags. It
    breaks at the last space within 120 outside a code span, keeps a quote's `> ` and a list item's indent, and leaves
    headings, tables, fences and front matter alone. Then it lints the whole file as `end-task`, `end-batch` and
    `save-brief` do and exits 1 on what is left (a token longer than a line). `refuse_findings` now opens with
    "(N problems; M over 120 columns: .venv/bin/python tools/check.py wrap <files> splits them)". The `markdown`
    `do:` hint names it for `make check` and `verdict`. arg-review: hand back after `wrap` ends GREEN, and
    re-wrapping section 1 is not an edit of the facts. Red proof: a `wrap_text` that returns its input fails
    `WrapTest`'s command test; breaks allowed inside code spans fail its quote test. Live: the B010 review with
    each paragraph and item joined back into one line (33 lines over 120, the longest 981) wraps GREEN with the same
    words in the same order. No rule retired: the review's lines were already linted, and the new line states it.
    Now impossible: a width refusal whose first line does not say how many lines are too wide and what splits them.
59. **A RED gate run keeps its report; an unchanged rerun that goes GREEN is explained** (2026-12-13). B010's fixup
    `make check-batch` failed 21 component tests, then went GREEN on an identical rerun; `B010-check-batch.log` holds
    only the green run (M6.7's check-task the same), and nothing asked why. Gate logs are gitignored
    (`.gitignore:36-38`, none tracked), and the user chose to keep it so: the logs carry home paths and stack traces.
    Now `check.py task|batch` tees its report and, on RED, writes it to main's `arg/red/` as
    `check-task.red-<head8>-<UTC>.log` (or `check-batch.…`), headed with HEAD, BASE and the failed checks, and prints
    the path. `make end-task` moves the unit's (same BASE) into `runs/<ID>/`, `make end-batch` the batch's into
    `batches/<B>-…`, both gitignored. A kept RED run at the commit the pass marker names is a rerun with no change:
    the report (end-task) or review (end-batch) must name the log on a `## Gate reruns` line with a registry id that
    exists (a new row, or the known flake's, M3.38 today); `env: <cause>` is enough only when every failed check is
    an infrastructure step (`deploy`, `smoke`); otherwise the command refuses. A RED followed by a fix commit needs
    nothing. A new quick check `tracked-logs` FAILs any tracked `docs/features/**/*.log` (a `git add -f`). Red proof:
    a rule that never objects fails `RedRunTest`'s rerun test, the new `EndTest` and the new `BatchTest`; a
    `command_levels` that keeps no log fails `RedRunTest`'s gate-level test; a `check_tracked_logs` that finds
    nothing fails its test (a force-added log with a home path). Rule added: arg-orchestrate §3.1's clause, which
    states the refusal; no rule retired. Now impossible: a RED gate's report is lost to a rerun, or a batch closes
    after an unchanged RED-then-GREEN in a test check with no registry row named.
60. **A batch fixes its own defects; the chain stops at a fix of a fix** (2026-12-14). Findings came back as new work
    after every batch: B009 2, B010 9, B011 8 (B010.review.md and B011.review.md §3/§5), because arg-review §4
    proposed its fix rows for the next batch and `make end-batch` closed over them. The user's rule from the start:
    "if we need to fix something in M1.18, which is done, let's add M1.18a, and add it to the batch". Now
    `tools/arg.py add --kind fix` needs `--fixes <ID|none>` (the row records `fixes:`); a row that fixes a task of the
    open batch joins that batch, outside `batchTasks`; `make end-batch` refuses while such a row is not done or
    cancelled (also after a `batch-remove`), and refuses a `proposal:` that names a task of the closing batch. The
    chain is bounded: a defect in a row that is itself a fix (`kind: fix` or `fixes:` set) does not join; the row is
    created blocked with the question, and joins only with `--user-word '<quote>'` (noted on the row); `end-batch`
    does not wait on the blocked one. The review is not run again after its fixes; each has its own falsifier, then
    `make check-batch` runs again. `arg.py check` names a `fixes:` link to no task. Red proof: the committed `arg.py`
    fails all seven `FixesTest` tests (four on the unknown flag); with only the `open_fixes` line removed, the two
    tests that close over an unsettled fix fail. Rule retired: arg-review §4 "the new fix rows from section 3 that
    block them". Now impossible: a batch closes while a defect filed against one of its tasks is open, or a defect
    in a fix files a further fix into the batch without the user's word.
61. **A falsifier round that found a defect on the task's own claim cannot say GO** (2026-12-14). In all three B011
    escapes the falsifier had found the defect and still said GO: M6.12 round 1 (mutation D survived 38/38, "not
    verdict-changing" because the brief's test plan omitted it), M6.24 round 1 (the cancelled branch still loses
    the tokens, "outside every Done-when item"), M6.21 (pixelmatch at YIQ 0.2 shown blind to a same-hue shift).
    Each round now carries `### Experiments`, `| E<n> | change | target | result |`; the target starts with
    `Done-when`, `fix`, `bug class`, `gate` (the task's own claim) or `outside` (older code), the result with
    `caught`, `escaped` or `equivalent`. `tools/check.py verdict_problems` (verdict, stamp, end-task) fails a round
    with no table, an unknown target or result, an escaped in-scope row under a round with no NO-GO, Findings other
    than `none` under a GO, and, for a task of kind fix, no `bug class` row. An escaped `outside` row leaves the
    verdict alone and is filed with `--fixes none`. Grandfathered: only tasks whose `startedAt` is at or after
    `check.EXPERIMENTS_FROM` (a row not started yet counts as after), so B011's rounds already written keep the older
    checks and its seven open fixes use the table from their first round. Red proof: the committed `check.py` errors
    on the five new `FalsifierTest` tests; with only the escaped rule turned off, the escaped-on-the-claim test
    fails for all four in-scope targets. Rules retired: arg-falsify §4 "Classing a code defect as an observation to
    be kind is a false verdict" and §2's "Does each Done-when item have a test" bullet (both are the table now). The
    agent definitions in the three harnesses do not restate the template, so only the skill changed. Now
    impossible: a stamp on a round whose own experiment escaped on a Done-when clause, a fix line, the bug class it
    fixes or a gate it should move, or on a round that lists a finding.
62. **Brief claims are checked by a command or by the first one to act on them** (2026-12-14, M3.41). B011: three
    briefs planned commit areas `make check` refuses (M6.23 `summary`, M4.40 `export`, M6.21 `client`), so the
    implementers substituted or reworded; M6.39's premise "the inner IsCapped guard is unpinned" was false at Base
    (a falsifier round, a block/unblock cycle, a work rejection); M6.33 named 6 of 22 changed PNGs; M6.21's contrast
    math was wrong. Now `save-brief` and `start-task` refuse a `## Commit plan` line that opens with an area outside
    `check.AREAS` (over the 156 committed briefs it names exactly five: those three plus M4.13 `reprocess` and M5.25
    `mock-garmin`, no false positive). arg-implement §1: before any code, run the Failing example and the premise at
    BASE and hand back `BLOCKED <ID> premise: <command> -> <output>` when either does not reproduce; the
    orchestrator blocks for an Amendment. arg-brief: every number, count or list in a brief is the output of a
    command quoted with it; a coverage-gap claim quotes the surviving mutation. Red proof: the committed `arg.py` and
    `check.py` fail `SaveBriefTest.test_save_brief_and_start_refuse_a_commit_area_make_check_refuses`. Rule retired:
    the template's "(at least one, real, run read-only)" note on the Failing example. Now impossible: a brief whose
    commit plan names an area `make check` refuses is committed or started.
63. **The OMP falsifier guard judges cp, mv, rm and their kind** (2026-12-14, M3.40). The external review of
    decisions 45 and 56 found `tools/falsifier_guard.py` judged edit/write, git, sed -i, perl -i, redirection and
    tee but not `cp`/`mv`/`rm`, so a restore by `cp` or a cleanup by `rm` in the main checkout passed. Now `cp`,
    `install` and `ln` are judged by where they write (the last operand, `-t DIR`, `--target-directory=`; `ln -s X`
    alone writes in the current directory), `mv`, `rm`, `rmdir`, `unlink`, `touch`, `mkdir` and `truncate` by every
    operand, each against the same boundary as a redirection (inside the worktrees or the verdict file), also behind
    `env`, `timeout` and the like; per-command options that take a value are skipped with it. The worktree's
    `node_modules` link stays allowed. Red proof: the committed guard fails three of the four new `FileCommandsTest`
    tests. No rule retired: the skill already states the boundary. Now impossible: an OMP falsifier changes a file
    of the main checkout or a lane with `cp`, `mv` or `rm`.
64. **What a brief, a falsifier round and a report state is checked, not believed** (2026-12-16, the architect's
    review of B013's fix rows). Seven failures passed every gate. (1) Briefs named paths that never existed (M6.72-81
    `src/Autonomics.Api/`, M6.85 `tools/Autonomics.FitIndex`) and filters that select no test (M6.75 `*Hypothesis*`,
    M6.79 `*WeeklyDigest*`), restated row notes as a Diagnosis (M6.77, M6.78) and missed a helper (M6.86 `plural()`);
    ten briefs needed amending (681f39f). Now `save-brief` refuses, outside the Touch: line, a path that does not exist
    (a new file is marked `(new)`), a `path:line` past the end of its file, a `--filter-class`/`--filter-method`
    selecting no class or test of its project, `--filter`, a T1/T2 Diagnosis with no `path:line`, and a T1/T2 brief
    with no `Searched:` line of `git grep` commands, each re-run, every file found named in the brief. (2) GOs with an
    unmet Done-when: M6.54's in-flight test stayed green ("E1 left it green", an Observation), M6.52's grep passed
    "under the documented interpretation", M6.70 counted "No tests ran" as caught. (5) M6.71's probe stop block was
    deletable with 119 tests green behind one row naming `382-400`. Now, for tasks started from
    `check.REVIEW_RULES_FROM`, the newest round's results open with a bare `caught:`/`escaped:`/`equivalent:`, a
    caught run that tested nothing is refused, Observations naming an experiment, a mutation, an untested path or a
    green test are refused, and a GO round's Done-when lines read `met:` or `pending:` (only check-task, the report);
    and the stamp and end-task need every branch line the change adds to production code (if, else, case, catch,
    when, ternary, `??`, `&&`, `||`) named by a caught or equivalent row at most 6 lines wide. (3) M6.60, M6.83 and
    M6.61 shipped visual regressions the rounds had opened. Now every changed baseline needs a `### Baselines` row
    whose last judgement is `right:`, against a checklist in arg-falsify (labels level with their rows, no solid brand
    fill for a state, nothing reachable only by hover, touch targets measured). (4) M6.83 said `h-5` (20 px) met the
    44 px rule. Now briefs (save-brief) and reports (end-task) refuse a target size said to be met with no test or
    `boundingBox` in its paragraph. (6) M6.67's brief banned test seams, M6.68's asked for them. The ban wins:
    `make check` `test-seam` refuses an added `internal` C# member or SPA export that only tests use (a comment is no
    use; whole history: one hit, `SyncService.WaitForBackfillAsync`); a brief that asks for one is
    `BLOCKED <ID> brief:`. (7) `.omp/config.yml` said implementers at high never stopped thinking; it now cites the
    lock-in (ImplG1, 1 of 18) and B013's 22 sessions at 87-100%. Red proofs: `tools/tests/test_review_rules.py` (each
    case is the cited one, cut down) fails on the committed `check.py`; on the real files the rules refuse M6.54
    round 1, M6.52 round 2, M6.70 round 1, M6.71's four branches at 8b8b3fe8, the ten pre-amendment briefs, M6.83's
    brief and report, and M6.68's `WaitForBackfillAsync` at bcf08ad. Not mechanical: a falsifier can still write a
    false `right:`; the row now names it. Rules retired: arg-falsify's baselines paragraph (replaced by the table)
    and arg-brief's "aliases or test-only members" trap (now the `test-seam` check). Now impossible: a brief naming a
    missing path or an empty filter is committed; a GO round hides an escaped experiment in Observations or a
    qualifier; a new branch or a changed shot is stamped without a named mutation or judgement; a test-only member
    lands.

65. **The orchestrator's TODO panel is rebuilt from the registry, never patched** (2026-12-16, B013). The user
    watches OMP's todo panel; no skill named it, so the orchestrator kept it on its own initiative. In B013's session
    the last update was 05:40Z; 26 spawns and about 25 settled rows later it still showed "M6.51 drawer" next while
    `make status-short` said 64/90. Its items were ranges no unit finishes ("M6.56-M6.66 (T1)"), the same brief work
    twice, and shape errors (`list[0].phase must be a string`, `Task entries must be plain strings`) were dropped
    unretried, the last one leaving the list unrebuilt after the batch changed. Now `make todo` (`tools/arg.py todo`)
    prints the whole panel as one OMP `init` call from the open batch: one item per row (id and title) in batch
    order, phases in progress, ready, blocked and close, the settled count in the phase name, `{"op":"rm"}` with no
    open batch; `--plain` gives the same items as lines for Claude Code's task list, where the rule holds too.
    arg-orchestrate sends it verbatim to show the plan, before every spawn, after every hand-back and after every
    registry command it runs; it writes no item and no incremental op; a todo error gets one verbatim resend, then
    one line to the user. Rule retired: "Show the plan (the batch file)" (the panel is the plan). Red proof:
    `TodoTest` in `tools/tests/test_arg.py` fails with settled rows left in the ready phase. Not mechanical: when to
    send is still prose (OMP gives an extension no way to set the list). Now impossible: a panel item no registry
    row finishes, a hand-shaped todo call, and a recovery that needs the orchestrator to remember what changed.

66. **Review items ride in a few rows; the Python suite runs only on its inputs** (2026-12-17, B013 retrospective).
    B013 ran 92 rows as 71 units: 70 rows were fixes, 36 of them fixes of fixes, most under 30 production lines. A
    unit costs about 40 minutes whatever it changes (falsifier ~14, check-task ~5, bookkeeping ~4, orchestrator
    ~3.5, a T2 brief ~19) against ~14 of the implementer's own work: a 1-30 line task took a median 27-28 minutes
    start to done, an 81+ line one 50. The rows came from two reviews filed one row per item (38, then ~25), because
    the orchestrator's "Fix items" rule said "give each a row first" and a fix of a batch task joins outside
    `batchTasks`, so nothing bounded it. Fix groups (4 consecutive T0/T1 rows) could not absorb T2 or scattered
    items. The user: "may be have 10 tasks, which includes all issues as if you do tiny tasks". Now
    `tools/arg.py fold <ID>` puts one more item on a ready fix, docs, infra or process row (`items:` on the row, at
    most `caps.bundleItems` 6, the tier only raised, the fix-of-fix rule as for `add`); `add`, `add --batch` and
    `batch-add` refuse a fix row past `caps.openFixes` (10) fix rows not started in the open batch and say to fold.
    A brief written before a fold (a lane slot, the architect writing ahead) is not trusted: `make start-task` and
    `make end-task` refuse a brief whose `## Done when` has no line tagged `[item <n>]` for each item, and `show`
    lists each as covered or MISSING; the falsifier's TASK pass takes those lines like any other. tests-py was 52%
    of check-task time (3.0 of 5.9 h, ~156 s a run) though no B013 task touched tools/: check-task now skips it with
    an INFO when every path changed since BASE is under `src/` or `docs/`, which the suite never reads (it reads
    tools/, deploy/, root files and the harness folders); check-batch always runs it. Separately, on the user's word,
    `make status OPEN=1` / `status-short OPEN=1` (`--open`) leave out done and cancelled rows whole, which
    `grep -v done` could not (wrapped titles left orphan lines). Fix groups stay for rows already filed. Rule
    retired: arg-orchestrate's "give each a row first". Red proofs: `BundleTest` and `StatusOpenTest` in
    `tools/tests/test_arg.py` and `PythonSuiteTest` in `tools/tests/test_check.py` go red with the cap, the start
    and end coverage checks, the item lint, the bundle cap, the status filter, the suite skip or its task/batch
    wiring removed. Now impossible: an open batch gaining an 11th fix row not yet started (38 review items become at
    most 10 units), and a folded item starting or finishing without its own Done-when line.

## B014 on one lane (2026-12-17, arg-process)
67. **Lanes clash on real code, not on the wire-contract mirrors or a shared file one unit names** (2026-12-17,
    during B014). The user asked: "Why batch regressed to single lane?" B014 had 9 open rows at `caps.lanes` 2, and
    `scope_clash` refused all 36 pairs. The tooling had not changed since 2026-12-10. The batch had. B013's fix rows
    touched disjoint files. B014's rows are features packed per decision 66, and every feature row changes the API.
    Two rules then refused every pair:
    - 8 of the 9 briefs name `api/types.ts`, `wireContract.json` and `wireContract.test.ts` (36, 28 and 28 pair
      hits). These files mirror the C# DTOs in `Autonomics.Models`, and `wireContract.json` is sorted by type name.
      Two rows that change the same DTO already clash on its `.cs` file, so the mirrors only refused rows that touch
      different DTOs.
    - An implicitly shared file clashed when either unit named it, so M5.30 (`Makefile`) was refused beside all 8
      feature rows.

    Cool-down exception: the rule was actively blocking work, with one lane idle. Decision 30 set the precedent for
    this same rule.

    What changed: `scope_clash` drops the "either names" list, so a shared file clashes only when both units name it.
    An overlap on a wire mirror (`check.is_wire_mirror`) is an INFO note at start. `make land` is unchanged:
    `scope_clash_paths` still counts the shared files and the mirrors as in every Scope, so main's change to one is a
    `NEW ROUND`, a rebase conflict exits 1, and `make check-task` gates the combined code. A wrong prediction costs a
    falsifier round, never an unreviewed merge.

    Effect on B014: 8 of 36 pairs may now share the lanes, M4.46 with M5.30 among them. The other 28 overlap on real
    code (`SettingsValidator.cs`, `SettingsDto.cs`, `AutonomicsDbContext.cs`).
    Left as it is: briefs naming the whole `ClientApp/visual/` directory, which overlaps every visual fixture.
    Narrowing those briefs is a brief-precision question for `arg-review`.

    Rule retired: decision 30's "scope_clash refuses a pair when either unit names an implicitly shared file". `--force`
    stays, for real overlaps.

    Red proof: `test_a_shared_file_clashes_only_when_both_name_it_and_wire_mirrors_are_a_note` and
    `test_one_dto_named_by_both_still_clashes_beside_the_mirrors` go red on the old `scope_clash`.
    `test_two_lanes_on_the_wire_mirrors_start_and_the_second_land_is_a_new_round` goes red when the mirrors are made
    soft at land.

    Now impossible: a lane idle beside a unit only because one of them names the Makefile, or because both mirror
    different DTOs into the wire contract.

68. **A whole `ClientApp/visual/` folder token is a note at lane start, not a clash** (2026-12-17, during B014). The
    owner asked: "explain why it still regressed to one lane?" #67 left briefs that name the whole
    `ClientApp/visual/` folder as they were. That token overlaps every visual spec, fixture and baseline. When M4.67
    started, its `visual/` token refused M4.60 (which clashes with it only on that folder) and M4.66 (only on
    `visual/ ~ visual/fixtures/wellness.ts` and `visual/ ~ visual/baselines/`). Every other ready row clashes with
    M4.67 on real code, so lane 2 sat idle.

    Cool-down exception: the rule was actively blocking work, as in #30 and #67.

    A brief check that refused the folder token was rejected. It would fail `make start-task` on six briefs B014 had
    already saved, and #51 accepts that an SPA brief cannot list every shot or fixture in advance.

    What changed: `scope_clash` treats an overlap as soft when both tokens are under `ClientApp/visual/`
    (`check.is_visual_harness`), unless both name the same file. Two rows naming `visual/pages.spec.ts` or one
    fixture still clash, because that prediction is precise. `make land` is unchanged:
    - Main's code under `visual/` inside a lane's Scope is still a `NEW ROUND` (`scope_clash_paths`).
    - Land still runs `make visual` in the lane when main's new commits and the lane both touch the SPA.
    - A rebase conflict still exits 1.

    Effect on B014: 7 free pairs become 11, adding M4.67 with M4.60 and with M4.66.

    Rule retired: #67's "Left as it is: briefs naming the whole `ClientApp/visual/` directory".

    Red proof: `test_a_whole_visual_folder_is_a_note_beside_other_visual_tokens` goes red on the old `scope_clash`.
    `test_main_changing_a_visual_fixture_is_a_new_round_for_a_lane_naming_the_folder` goes red when
    `scope_clash_paths` skips visual paths. `test_one_visual_file_named_by_both_still_clashes` keeps the precise case
    hard.

    Now impossible: a second SPA lane idle only because a brief names the whole `ClientApp/visual/` folder.

## The OMP falsifier may wait (2026-12-17, arg-process)
69. **The OMP falsifier guard lets `wait` through** (2026-12-17). The owner asked: "Should we fix process?" Oh My Pi
    mounts `wait` on every agent that has bash, so the falsifier's tools are the seven in its definition plus `wait`.
    `wait` blocks until one of the agent's own background jobs finishes, and it changes no file. The guard of #45
    knew only the seven and blocked `wait` as an unknown tool. That happened 25 times in 19 falsifier runs across
    B011–B014 (in the 2026-12-13, 2026-12-15 and 2026-12-17 sessions, M5.22's falsifier and B014's M4.67 among them).
    Each time, the falsifier fell back to `sleep 120` and `kill %sleep-1`, which AGENTS.md forbids: 14 bash calls of
    that kind. The block also gave the same advice for every block, "Mutations belong in …", so a call that mutates
    nothing was described as a mutation.

    Not a cool-down case: the failures happened in the OMP sessions, not in this one, and they recur in four batches.
    The rule was also actively blocking work, the exception of §1.

    What changed: `falsifier_guard.py` allows `wait` alongside read, grep and glob. The advice is now part of the
    guard's tested answer instead of a suffix added by the extension. A file change still says it belongs in the
    `falsify-<ID>` worktree. An unlisted tool says which tools the guard knows and to answer
    `BLOCKED <ID> permission: <tool>`. The extension adds advice only to its own fail-closed blocks: no working
    directory, or a guard that did not run or printed nothing. Claude Code and Antigravity are unchanged: Claude Code
    collects a background command through its notification and has no such guard, and Antigravity has no tool-call
    hook.

    Rule retired: none added. The prose rule against `sleep` loops in AGENTS.md stays, and now the falsifier can
    follow it.

    Red proof: on the old guard, `test_wait_for_a_background_job`, `test_an_unlisted_tool_is_not_called_a_mutation`
    and `test_a_file_change_says_where_it_belongs` fail (3 of 33). On the new guard all 33 pass.

    Now impossible: an OMP falsifier that started a gate in the background being refused the tool that collects it,
    and so pushed into a forbidden `sleep` loop.

## Seven B014 process defects (2026-12-18, arg-process)
The owner asked: "Analyze performance and any issues with process which we didn't fix yet. We fixed "wait" in
falsifier. Any other issues like this." The architect's analysis of the B013 and B014 Oh My Pi sessions named six
defects. The owner had all six fixed now, not filed as rows, and added a seventh. Not a cool-down case: the failures
happened in the OMP sessions, and the owner set the scope in this one.

70. **A re-check on OMP is a new falsifier session** (2026-12-18). AGENTS.md said re-checks "resume the same falsifier
    … never a cold one". OMP's `task` tool has no resume parameter, so the rule could not be met there. Every
    re-check was a new session file: 22 of 22 in B013 and 21 of 21 in B014. They were also cheaper than round 1,
    15.7 against 20.3 minutes, and about 5k against 12.8k first-request tokens.

    What changed: re-checks continue the same verdict file. Claude Code and Antigravity resume the falsifier. On
    OMP a re-check starts a new falsifier, which reads `falsifier.md` first. The rule's text in AGENTS.md, arg-falsify
    (description and §7), arg-implement §5, the three falsify definitions and the README now say so.

    Rule retired: "never a cold one".

    Red proof: none. This is prose, and no check reads it.

    Now impossible: a rule that every OMP run breaks by construction, which taught the agents that the rules bend.

71. **A piped verdict command is blocked on OMP and Claude Code** (2026-12-18). Every role piped verdict commands
    despite AGENTS.md. B014 piped `dotnet test … | tail` 561 times, `make check | tail` 87 times and unittest 75
    times; B013 piped `dotnet test` 909 times and `make check` 167 times. A pipe reports the last command's status,
    so `make check | tail` exits 0 on a red gate.

    What changed: `tools/pipe_guard.py` blocks a pipeline when a stage other than the last is a verdict command,
    unless `set -o pipefail` came first. The verdict commands are:
    - make check, check-task, check-batch, land, end-task, e2e, visual and test*;
    - `dotnet test`, and `dotnet format --verify-no-changes`;
    - `python -m unittest`, `tools/check.py`, vitest and `npm test`.

    Its reason gives the unpiped form, a redirect to a log plus `echo "exit $?"`. The callers:
    - `.omp/extensions/pipe-guard.ts`, for every OMP agent;
    - a Claude Code PreToolUse hook on `"$CLAUDE_PROJECT_DIR"/tools/pipe_guard.py`, which works in lanes and from
      any working directory.

    Both fail open when python is missing or the input cannot be read: the guard is advice, not a boundary. The hook
    applies to every Claude Code session in this repository, the architect's and the owner's included, not just the
    agents. Antigravity has no tool-call hook (#69), so its AGENTS.md line stays the rule there.

    Rule retired: arg-brief's known trap "A piped verdict command … never pipe". The AGENTS.md line now names the
    guard.

    Red proof: `test_pipe_guard`'s block tests fail at BASE (no guard). The settings test runs the hook from `/` and
    with no python3 on PATH (exit 0).

    Now impossible on OMP and Claude Code: reading a red gate as green through a pipe.

72. **The falsifier's worktree is made by `tools/arg.py scratch`; the guard judges a link where it lives**
    (2026-12-18). B014 had 98 guard blocks in 37 falsifier sessions. The skill told the falsifier to
    `ln -s` main's node_modules into `falsify-<ID>`. Once that link existed, the guard realpath'd every operand, so
    removing or replacing the link itself counted as a change to main. FixGroupB, FalsM459 and FalsM233 were blocked.
    FixM458 lost its vitest rerun, and FalsM459 moved its SPA work to a sibling worktree.

    What changed:
    - `tools/arg.py scratch <ID> [--at <sha>]` (`make scratch`) makes `falsify-<unit>`, or moves it to the sha. The
      default is the lane's HEAD, else main's. It links main's `.venv` and `node_modules` with `link_shared_dirs`,
      which now replaces a link that points anywhere else. It refuses over a left mutation and prints `W=`.
    - The guard judges the operands of rm, unlink and rmdir, mv's sources, and ln with `-n`/`-T` where the symlink
      lives.
    - A trailing slash, `cp` into the link, `ln` without `-n` and redirections are still judged at the target.

    Rule retired: arg-falsify §1's `git worktree add` + `ln -s` recipe.

    Red proof: `LinkTest`'s allow cases and `ScratchTest` fail at BASE. The through-the-link cases pass at both, as
    pins.

    Now impossible: a falsifier without node_modules or .venv in its worktree, or blocked from repairing its own link.

73. **A commit outside the unit's Scope is set aside or owned before end-task records it** (2026-12-18). 9bfccd2, an
    architect tools commit on main while M5.30 worked there, was recorded in M5.30's `commits` and `falsifierGoSha`.
    end-task's coverage gate then forced falsifier round 3 on its branches.
    - `make land` already takes BASE at main's pre-land HEAD, so main's commits from before a land never counted.
    - The gaps were lanes 1, where the task works on main, and the landing window before end-task.

    What changed:
    - `tools/arg.py aside <sha>… [--own] --why` writes marks to the main worktree's `arg/aside`.
    - `task_commits` and coverage (branch lines, baselines) leave aside commits out. `--own` keeps a commit as the
      unit's.
    - So that this does not rely on memory, `check.unscoped_commits` lists each commit since BASE that touches
      nothing in the unit's Scope (or a shared file) and is not marked. The unit's `task(<ID>)` commits and
      inert-only commits are exempt.
    - `make check` shows the list as INFO `unscoped`. `make end-task` refuses, naming each sha with both fixes.
    - arg-process §6 tells its sessions to aside their own commits.

    Red proof: `AsideTest`, the 9bfccd2 shape, fails at BASE: end-task recorded the foreign commit, and coverage asked
    for an experiment on its branch. The lane test pins commits that arrive before and during the landing.

    Now impossible: another session's commit recorded as a task's work, or judged by its falsifier, without anyone
    saying so.

74. **The review's facts come from records** (2026-12-18). B014.review.md wrote three facts from memory: "the same
    model as Swift's B013", "local Ollama", and "No production deploy happened". The OMP `model_change` records said
    ThinkingCap Q8_0 (B013 ran Swift), and production's `/api/status` reported 4c1f6e2, a commit of B014.

    What changed: `tools/review_facts.py` and `batch-facts` add three lines.
    - `check-batch:` the pass stamp and the log's verdict.
    - `models:` from the OMP `model_change` records and the Claude Code messages of sessions started in the batch
      window. The provider prefix, a host name, is dropped.
    - `production:` production's `/api/status` commit and where it stands against the batch. The host is the
      effective value the deploy scripts use (`site_value`, the gitignored `deploy/site.local.env` winning). With no
      override the line says `no site.local.env`, and the host is never printed.

    The milestone exit and its open tasks were already printed, so §1 loses nothing it held. `batch-facts --write`
    puts the facts into the review as section 1, between markers with a sha256. `save-review` and `end-batch` refuse a
    section 1 that is anything else, and a claim elsewhere cites the block or a command.

    Rule retired: arg-review §1's "Write section 1 of the review from them", where the reviewer copied the facts by
    hand.

    Red proof: `test_review_facts` covers the override host fetched (not `autonomics.example`), no fetch without the
    override, and an edited or an added fact refused. All of them fail at BASE.

    Now impossible: a model, a production state or any other fact in section 1 that no record shows.

75. **The proposal states its lane pairs** (2026-12-18). Two B014 implementers ran together only 14.7% of the batch.
    The proposed rows shared SettingsValidator, SettingsDto and the settings files, and the proposal never ran an
    order or overlap tool.

    What changed: `tools/arg.py order --tasks IDS` (`make order TASKS=…`) and `make start-batch` print
    `lane pairs: <free> free of <all> (<n> without a brief Scope)`, plus why each other pair cannot pair. A pair is
    free when neither waits on the other and both brief Scopes exist and do not clash. arg-review copies the line under
    `proposal:` and reorders or swaps rows when few are free. `save-review` and `end-batch` refuse a missing or
    different line.

    A brief written after the review changes the count, so the review is saved again: one more commit, and the reason
    the line is re-read at end-batch.

    Red proof: `LanePairsTest` gives 0 free for two rows sharing SettingsValidator and 1 free for disjoint rows.
    `SaveReviewTest` refuses a wrong line.

    Now impossible: a proposal accepted without anyone seeing how many of its rows can run side by side.

76. **The reviewer commits the review** (2026-12-18). The owner: "after review, review artifact is left uncommitted.
    It should be committed by review agent. And then if I reject it, updated, but it should not be untracked in repo
    after review." B014.review.md sat untracked in the tree.

    What changed: `tools/arg.py save-review <B> <file>` (`make save-review`) runs every check `end-batch` runs on the
    file, then commits only that file as `batch(<B>): review`:
    - section 1's block;
    - the proposal ids;
    - the `lane pairs:` line;
    - the workflow-file lint.

    It runs again after a rejection, as a new commit, never an amend, and refuses with "nothing to save" when nothing
    changed. `end-batch` refuses an untracked or changed review and commits only the registry. arg-review §7 ends with
    the save, as do the three review definitions, and arg-orchestrate counts an unsaved review as not done.

    Rule retired: none. The reviewer's "never commit" becomes "your only commit is the review".

    Red proof: `SaveReviewTest` shows end-batch refusing an untracked review, a clean `git status` after save-review
    and end-batch, and a second save landing on top of the first. All of it fails at BASE.

    Now impossible: a batch review left untracked after the review, or closed from text that is not in git.

77. **Brief rules cover toolchain-forced files, compilable red recipes, SPA validation pins, and API goldens**
    (2026-12-18, M3.44). B013 hit five Scope-miss and red-recipe failures (`M4.2` `FitRawSet.cs`, `M4.42`
    `dayTags.ts`, `M4.44` `App.test.tsx`, `M4.47` `StatusBar.test.tsx`, `M6.26` `_requestDelay`). B014 repeated the
    Scope misses (`M4.46`, `M4.59`, `M4.66`, `M4.67` `RunClassifier.cs`), left SPA client-side validation and
    `400`-mapping branches unpinned (`M4.56` `form.ts`, `M4.62`, `M4.67`), and reached `make check-task` RED on
    `ApiGoldenSnapshotTests` (`M4.67` at `4f7c072d`).

    Why prose, not a `tools/check.py` check (#12, `arg-process` §2): `SA1402` splits, `react-refresh` helper
    extraction, required-field mock ripples, and SPA validation branches cannot be statically predicted from
    unimplemented code when writing a brief. A narrow DTO-vs-golden check can be evaluated separately later.

    What changed: `.claude/skills/arg-brief/SKILL.md` and `docs/features/templates/brief.md` now require:
    - `SA1402` (`Directory.Build.props:18`): new C# types get their own `<TypeName>.cs` `(new)` file in `Touch:`.
    - `react-refresh/only-export-components` (`eslint.config.js:12`): non-component helpers go in a sibling `.ts`
      `(new)` module in `Touch:`, never exported from a `.tsx` file.
    - Caller/test greps over both `'*Tests*'` and `src/Autonomics/ClientApp/src/` so path-keyed fetch mock maps,
      required-field fixtures, count pins, and `private` → `internal` reuse targets land in `Touch:`.
    - Red-first C# recipes that compile under `TreatWarningsAsErrors=true` and `AnalysisMode=All` (no never-read
      fields triggering `IDE0052`, `.editorconfig:469-470`).
    - Named tests for every added SPA client-side validation branch and server `400` field-path mapping branch
      (`splitProblem`) in briefs touching forms/editors or `form.ts`.
    - `Touch:` golden baseline paths, `ApiGoldenSnapshotTests` (or `ExportComponentTests.cs`) filter runs, and a
      golden re-accept step in `## Commit plan` when changing a snapshotted GET response DTO or Markdown export.

    Rule retired or tightened (`DECISIONS 12`, `arg-process` §6): tightened `Touch:` `"1–4 files"` wording so
    toolchain-forced files are listed explicitly; retired the C#-only `## How` step 3 grep (`'*Tests*'`) in favor
    of searching both `'*Tests*'` and `src/Autonomics/ClientApp/src/`; tightened unverified red-recipe prose to
    compile cleanly under `AnalysisMode=All`. `DECISIONS 70–76` are unchanged.

    Red proof: failing-example `grep -n -E` returned exit 1 at Base and exit 0 after; each rule group fails its
    matching `grep -n -E` when removed in the falsifier's scratch worktree.

    Now impossible: a brief compliant with `arg-brief` and its template that omits a toolchain-forced file, prescribes
    an uncompilable `IDE0052` red recipe, or leaves SPA validation branches and golden re-accepts unpinned.

78. **The commit-msg hook refuses a commit subject outside AREAS before the commit exists** (2026-12-20, M4.85). The
    subject rule (`SUBJECT`, built from `AREAS` in `tools/check.py`) was enforced only after the fact: `check_history`
    reports each commit in BASE..HEAD whose subject fails it, and `commit_plan_findings` (decision 62, the M3.41
    family) only checks the brief's planned subjects. A commit added beyond the plan exists before any check sees it,
    and a lane may not amend, so the M4.8 lane commit `1bc5d520` (`test: …`) cost a relane (86a2bfeb).

    What changed: `tools/check.py subject <file>` exits 0 when a message file's first line matches `SUBJECT`, else 1
    with one stderr line (the history finding's wording; no second regex); `tools/hooks/commit-msg` (mode 755, `sh`)
    runs it with the hook's own checkout `.venv/bin/python` (`python3` as the fallback); `core.hooksPath=tools/hooks`
    — relative, so git resolves it in each worktree and lane — is set idempotently by `make bootstrap`
    and by `make start-task`. The owner's own commits on main get the check too: the same rule `make check`
    already enforces. `git commit --no-verify` skips the hook and the history gate stays the backstop, unchanged;
    rebase and cherry-pick do not run `commit-msg`, so `make land` and relane are unaffected. The user settled the
    mechanism (a versioned hook vs a cheaper relane) on the B020 review (2026-12-20).

    Red proof: `CommitSubjectHookTest` (temp repos, `core.hooksPath` per repo, never this repo's config) fails at
    BASE — no hook, no `subject` subcommand — and after, a temp-repo `git commit -m "test: x"` exits non-zero with
    HEAD unmoved while `tests: x`, `task(M1.2): x` and `batch(B001): x` commit.

    Now impossible: a lane commit whose subject `make check` would refuse exists and costs a relane.

79. **`save-brief` refuses a brief whose Python test command cannot run, and judges `-k` with unittest's own loader**
    (2026-12-20, M4.86). A dotted `-m unittest tools.tests.<module>` command dies on `helpers` before it tests
    anything (M4.81's brief quoted one), and `discover -s tools/tests -k <pattern>` whose pattern selects no test
    exits 5 `NO TESTS RAN`: a failing example or Done-when built on either never goes green.

    What changed: `test_command_findings` reads Python unittest commands too. A dotted `tools.tests.` token is
    refused unless its paragraph quotes it as a dead example (`PY_DEAD`); a real `discover -s tools/tests -k <p>`
    pattern must select a test — or the brief must call the pattern itself a new test or new class (the identifier
    follows the phrase, nothing else in between) — or it gets a finding. The selection is decided by running
    unittest's own loader in one child process (`python_k_probe`): `sys.executable`, cwd the repo, the patterns as
    arguments, `TestLoader.testNamePatterns` with the `*<p>*` wrapping `unittest.main` builds, and `.discover` from
    the line's own resolved start dir (`-s tools/tests/` is tools/tests; a bare `discover` starts at `.`, where
    tools/tests is no package and selects nothing), counting every selected test except a `_FailedTest`, so the
    check agrees with real discovery by construction. A test module that fails to import is one finding naming it
    and never satisfies `-k`. Placeholders (`<Name>`, `...`), a dangling `-k` and `-s` aimed elsewhere are not
    judged.

    Why the loader and not a source scan: the first attempt (lane `lane-old/M4.86-1`, 5bf65e4f) scanned
    `tools/tests/*.py` for `class` and `def test_` names, and falsifier rounds 1-4 each found one more corner
    where the scan and discovery disagree — helper modules, base classes without tests, module-level `def test_`
    functions, a non-`TestCase` class with test methods. A static copy of discovery never runs out of corners;
    the loader answers exactly (architect probe at Base: 0.17 s, `*GrafanaAlertRuleTests*` → 5, `LanePathTest` → 1,
    `NoSuchThingXyz` → 0).

    The loader imports the test modules, so a module with import-time side effects would run them at save-brief.
    Nothing in `tools/tests` has any today (pure definitions and the `helpers` import); one that grew them would
    surface as the import-error finding above. The child drops `PYTHONPATH`; discovery puts `tools/tests` on
    `sys.path` itself.

    Red proof: the five `BriefFactsTest.test_m4_86_loader_…` tests (temp repos, each checked against what
    `unittest discover -s tools/tests -k <p>` really does in the same repo) fail at BASE, and three of them also
    fail against the first run's static scan (a non-`TestCase` class, a mixin base, a broken import).

    Now impossible: a brief whose Python test command exits 5 before testing anything saves without a finding.
