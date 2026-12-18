# M6.115 — falsifier

## Round 1 — 12ffd9bc (first pass)
**CODE:** n/a (T1; M6.115 is T0 prose)
**Class:** -
**TASK (M6.115):** GO
**TASK (M6.117):** GO
**Experiment:** I reverted the `sessionCount` prop to the all-sessions count in the falsify worktree; I expected the
new pin to go red; it did, and the same pin fails on a BASE checkout with only the test copied in.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted `sessionCount` to `group.sessions.length` at RunGroupView.tsx:330; ran the file | fix: RunGroupView.tsx:330 | caught: pin red, "first 2 vs last 2 of 3" missing, 1 failed 64 passed; flagless sibling green (4-0 equals the old count) |
| E2 | Checked out BASE 5801bc9d with only the new pin copied in; ran the file | Done-when 1 (M6.117) | caught: pin red at Base, same message as the claim, 1 failed 64 passed; 65 passed at HEAD |
| E3 | magick difference bbox BASE vs HEAD per runs shot, cropped the strip old/new, read it | Done-when 2 (M6.117) | caught: one caption line differs per shot (614x14 desktop, 213x12 mobile); crops read "of 13" then "of 11", deltas and note identical |
| E4 | Grepped DATA.md:97-99 for each `Sections` name plus `updated_at`, plus control `hr_zones` | Done-when 1 (M6.115) | caught: all six names once each; control zero hits; changed lines 115/116/118 columns |
| E5 | Flipped the flag predicate at RunGroupView.tsx:312 to `=== ""` (never true); ran the file | bug class: RunGroupView.tsx:312 | caught: pin and "notes the excluded runs" red, 2 failed 63 passed; the caption only counts what the predicate drops |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| pages.spec.ts/runs-desktop-light.png | Long run Z2 caption "first 3 vs last 3 of 13" old, "of 11" new (13 sessions, 2 flagged) | right: one caption line moved to the eligible count; deltas and exclusion note identical |
| pages.spec.ts/runs-desktop-dark.png | Same strip, dark theme, "of 13" then "of 11" | right: only the caption count moved |
| pages.spec.ts/runs-mobile-light.png | Mobile caption wrap, "of 13" then "of 11" on the caption line | right: bbox is the caption line; header and note untouched |
| pages.spec.ts/runs-mobile-dark.png | Same mobile strip, dark | right: only the caption count moved |

### Outside the change
none

### Done-when
- M6.115 names all five sections plus `updated_at`, matching AppSettingsTable.cs:29 — met: E4; `Sections` at
  AppSettingsTable.cs:29-30 is exactly the six names DATA.md:97-99 lists.
- M6.115 prose-only, make check GREEN — met: `git show --name-only 8007194` lists only `docs/infra/DATA.md`;
  `make check BASE=5801bc9d` in the lane prints "check: GREEN".
- M6.117 caption counts the eligible sessions; pin red at Base, green at HEAD — met: E2 red at Base, E1 mutation
  caught, 65 passed at HEAD.
- M6.117 runs baselines move with the flagged fixture, in their own `tests:` commit — met: fixture flags longRuns 3
  and 9 of 13 (runs.ts:48); 12ffd9b carries the pin plus the four runs PNGs; E3 shows the move is caption-only;
  the report's `## Visual baselines` list is pending: the report follows the GO.
- M6.117 make check GREEN; falsifier TASK pass with the sessionCount mutation caught — met: "check: GREEN"; E1.
- M6.117 scope: header count and strip labels untouched — met: the diff's only changed production line is
  RunGroupView.tsx:330.

### Observations
- M6.115's commit area is `data:` where the brief's plan said `docs data:`; the history gate rejects multi-area
  messages and the reword was message-only: per-commit `--name-only` lists match each brief's Scope.
- The claim's full-suite 1334 passed was left to the gate; this round re-ran the quick gate and the target file.

### Not reviewed
Full SPA suite (1334) and dotnet suites — the check-task gate after this round runs them.

## Round 2 — 3ceb88e2 (re-check of round 1)
**CODE:** n/a (T1; baselines-only round, the code was GOed in round 1)
**Class:** -
**TASK (M6.115):** GO
**TASK (M6.117):** GO
**Experiment:** I reverted the newly accepted desktop baseline to its 12ffd9bc version in the falsify worktree and ran
`make visual` there; I expected the visual gate to go red on exactly that shot and stay green on the mobile one; it
did — 1 failed `[desktop-light]` activity drawer, 85 passed — so the 86-green at 3ceb88e2 is not vacuous, and the
pixel probes show each accepted PNG differs from its old baseline only on the deltas-caption count line.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | magick AE + trim of 12ffd9bc vs 3ceb88e2 per shot, cropped the strip old/new and read it | Done-when 1 (M6.117) | caught: 807 px desktop, 236 mobile, all inside one 614x14 / 213x12 line at the caption; crops read "of 13" then "of 11", dates, Avg pace/HR/Respiration and the exclusion note identical |
| E2 | `git show --name-only 3ceb88e2` and `git diff --stat 12ffd9bc..3ceb88e2` | Done-when 2 | caught: the two drawer PNGs and nothing else, in one `tests:` commit |
| E3 | `make visual` at lane HEAD | Done-when 3 | caught: 86 passed, 0 failed, 26 skipped, exit 0 — the accepted baselines are what the code renders |
| E4 | copied the old desktop baseline over the new one in the falsify worktree; `make visual` | gate: visual (planted control) | caught: 1 failed `[desktop-light]` :37, 85 passed, mobile green; the gate is not blind to these baselines |
| E5 | read interactions.spec.ts:37-43 | Done-when 1 (M6.117) | caught: the shot opens `/autonomics/runs?activity=…`, a runs-page view of the moved caption, light theme only |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | drawer over the runs page: verdict line, then "first 3 vs last 3 of 13" old vs "of 11" new; deltas -8.2 s/km, +0.7 bpm, -0.5 brpm and the orange exclusion note identical | right: the only moved pixels are the count on the caption line (807 px in one 14 px line) |
| interactions.spec.ts/activity-run-mobile-light.png | same strip on mobile, caption on its own line, deltas wrapped below; "of 13" then "of 11" | right: 236 px in one 12 px line; header, deltas and note untouched |

### Outside the change
none

### Done-when
- each accepted shot differs from its old baseline only on the caption count line — met: E1 (single-line bbox; crops
  read "of 13" then "of 11"; every pixel outside the bbox identical by construction of the difference image)
- 3ceb88e2 changes only the two PNGs — met: E2
- `make visual` green at lane HEAD — met: E3; the planted control E4 shows the gate reads these two baselines
- brief: every changed PNG listed under `## Visual baselines` with its reason — pending: the draft report update
  follows this GO (the report still lists the four runs PNGs; the main gate reads it at end-task)

### Observations
- the falsify worktree held a stale `node_modules` symlink into the repo; the guard blocks rm/ln/cp through it (its
  realpath leaves the boundary) but reads resolve, so the worktree visual run used it as-is
- the claim's bboxes (613x14+180+1970, 211x12+116+2353) differ from my trim by 1-2 px of padding (614x14+179+1970,
  213x12+115+2353): same single line; the AE counts 807 and 236 match the claim exactly

### Not reviewed
none

## Round 3 — 3ceb88e2 (re-check of round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK (M6.115):** GO
**TASK (M6.117):** GO
**Experiment:** I reverted the production caption fix in the falsify worktree (`sessionCount` back to
`group.sessions.length` at `RunGroupView.tsx:330`) and ran `make visual` there; I expected the two newly accepted
drawer baselines to go red against the reverted SPA and the runs shots with them; they did — the drawer shots failed
on both projects (AE 807 desktop / 236 mobile px, one caption line; crops read "of 13" against the baselines' "of 11",
deltas and dates identical) and all four runs-page shots failed on the same line — and after `git restore` a full
`make visual` was green again (86 passed, 26 skipped, exit 0). The accepted drawer baselines pin the eligible-count
caption through the real render path: the bug class, any path putting the all-sessions count back into the caption,
is caught by the gate on both the drawer and the runs page, not only by the vitest pin.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Reverted `sessionCount` to `group.sessions.length` at RunGroupView.tsx:330 in the falsify worktree; `make visual ONLY='activity drawer at the first run'` | bug class: RunGroupView.tsx:330 — caption counts all sessions again | caught: 2 failed, [desktop-light] + [mobile-light] activity drawer; AE 807/236 px in one caption line; crops read "of 13" vs baseline "of 11", deltas and dates identical |
| E2 | Same mutation; `make visual ONLY='runs'` | bug class: RunGroupView.tsx:330 via the runs page | caught: 4 failed, runs desktop/mobile x light/dark, desktop AE 807, crop "of 13" vs "of 11"; the 4 passed are scenarios `api-error › runs`, which has no deltas caption — the gate moves on the caption, not on the page |
| E3 | `git restore` the mutated line; full `make visual` at HEAD | Done-when 3 (M6.117): gate green at HEAD | caught: 86 passed, 26 skipped, exit 0 — green restored, so the E1/E2 reds are the mutation alone |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | reverted render puts "first 3 vs last 3 of 13" on the caption line (AE 807 px) against the baseline's "of 11"; deltas -8.2 s/km, +0.7 bpm, -0.5 brpm and dates identical | right: the shot pins the eligible count through the real render; red when the fix reverts (E1), green at HEAD (E3) |
| interactions.spec.ts/activity-run-mobile-light.png | same strip on mobile, AE 236 px, "of 13" vs "of 11", deltas wrapped below identical | right: same; the 236 px matches round 2's caption-line measure exactly |

### Outside the change
none

### Done-when
- M6.115 names all five sections plus `updated_at` — met: round 1 E4; `git log 8007194..HEAD -- docs/infra/DATA.md`
  is empty, the prose is unchanged since
- M6.115 prose-only, make check GREEN — met: round 1 (`git show --name-only 8007194` is DATA.md only; check GREEN);
  unchanged since
- M6.117 caption counts the eligible sessions; pin red at Base, green at HEAD — met: round 1 E1/E2; this round E1/E2
  show the visual gate pins it on the drawer and the runs page alike
- M6.117 runs and drawer baselines move with the flagged fixture, in their own `tests:` commits — met: rounds 1-2;
  `git diff --stat 5801bc9d..HEAD -- src/` is one production line, the pin and six PNGs
- M6.117 make check GREEN; falsifier TASK pass with the sessionCount mutation caught — met: rounds 1-2; E3 green at
  HEAD, E1 catches the mutation visually
- M6.117 scope: header count and strip labels untouched — met: `git diff 5801bc9d..HEAD -- src/` shows only the
  `sessionCount` line in production

### Observations
- Playwright's pixel count (2058 on the desktop drawer) is pixelmatch's anti-aliased fringe count; ImageMagick AE on
  the same pair is 807/236, exactly round 2's caption-line counts — the gate's red is the caption line

### Not reviewed
none

## Round 4 — 3ceb88e2 (NEW ROUND after a refused `make land`: lane rebased onto 12ffd9bc, no new commits)
**CODE:** n/a (T1; the tree is byte-identical to rounds 2-3 — HEAD sha unchanged, git content-addresses the tree)
**Class:** -
**TASK (M6.115):** GO
**TASK (M6.117):** GO
**Experiment:** The round's risk is the rebase, not the code. I probed whether the rebased lane carries exactly the
group's change (ancestry + per-commit file lists), traced the lane check's only two FAILs to the recorded M3.45
false positive by reading `started_task_ids`/`workflow_root` and the two reports, and reverted the caption fix in
the scratch worktree and re-ran the pin on the bytes being landed. I expected: one commit on main, the FAILs from
the M6.115 report the lane alone resolves, and the pin red under the mutation. All three held: 12ffd9bc..HEAD is
exactly the two drawer PNGs, the mechanism is the recorded one, and the pin caught the reverted count (1 failed,
renders "of 4" against the expected "of 3").

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `git merge-base --is-ancestor 12ffd9bc HEAD`; `git log --oneline 12ffd9bc..HEAD`; per-commit `git log --name-only 5801bc9d..HEAD`; `git status --porcelain`; `git diff --stat 5801bc9d..HEAD` | Done-when: nothing crept in via the rebase | caught: main HEAD 12ffd9bc IS the lane's pin+runs commit and an ancestor of HEAD; 12ffd9bc..HEAD is exactly 1 commit (3ceb88e, the 2 drawer PNGs, 0 lines); per-commit files match each brief's Scope (8007194 DATA.md only; 7d66a46 RunGroupView.tsx only; 12ffd9b pin + 4 runs PNGs; 3ceb88e 2 drawer PNGs); cumulative 9 files +14/-3; lane clean, no rebase leftovers |
| E2 | read tools/check.py:471-479 (workflow_root), :2289-2300 (started_task_ids), :2302-2312 (check_visual_baselines); reports in lane vs main; section greps of both reports | gate: visual-baselines (the lane's only FAIL x2) | caught: mechanism is the recorded false positive — workflow_root = the main worktree (first `worktree ` line), the lane branch regex resolves started_task_ids to [M6.115] only, M6.115.md (main, untracked) has no `## Visual baselines` section, and M6.117.md — which lists all six PNGs with reasons at :43-55 — is never read in the lane; changed since BASE 12ffd9bc is exactly the 2 drawer PNGs, so the log's 2 FAILs are precisely that, every other check ok or INFO-skip |
| E3 | reverted `sessionCount` to `group.sessions.length` at RunGroupView.tsx:330 in the falsify worktree; `npx vitest run src/runs/RunGroupView.test.tsx` | bug class: RunGroupView.tsx:330 — caption counts all sessions again (round 3 E1 re-applied on the landing bytes) | caught: 1 failed 64 passed — the pin "counts the eligible sessions in the deltas caption when a session is flagged" red, rendering "first 2 vs last 2 of 4" against the expected "of 3"; the flagless sibling stays green (4-0 equals the old count); `git restore` then `status --porcelain` empty |
| E4 | `magick compare -metric AE` of 12ffd9bc vs HEAD per drawer shot; `git log 8007194..HEAD -- docs/infra/DATA.md` | Done-when (M6.117 baselines move on the caption line; M6.115 prose unchanged) | caught: AE 807 (desktop) / 236 (mobile) — exactly the round 2/3 single-caption-line counts the report cites; DATA.md has zero commits since 8007194 |
| E5 | `npx vitest run src/runs/RunGroupView.test.tsx` at the fresh worktree HEAD before the mutation | Done-when 1 (M6.117): green at HEAD | caught: 65 passed (65), 1.44s — matches the claim's re-run |

### Findings
none

### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | drawer over the runs page: verdict line, then "first 3 vs last 3 of 13" at 12ffd9bc vs "of 11" at HEAD; AE re-measured this round at 807 px, all in one 14 px caption line (rounds 2-3 crops); deltas -8.2 s/km, +0.7 bpm, -0.5 brpm and dates identical | right: the shot pins the eligible count through the real render; red when the fix reverts (E3 class, rounds 3 E1), green at HEAD (E5) |
| interactions.spec.ts/activity-run-mobile-light.png | same strip on mobile, caption on its own line, deltas wrapped below; AE re-measured at 236 px in one 12 px line; "of 13" then "of 11" | right: same; header, deltas and exclusion note untouched |

### Outside the change
none

### Done-when
- M6.115 names all five sections plus `updated_at`, matching AppSettingsTable.cs:29 — met: round 1 E4; the prose is
  unchanged since (E4: `git log 8007194..HEAD -- docs/infra/DATA.md` empty); DATA.md:97-99 still lists
  `throttle`, `run_classification`, `targets`, `strength`, `training_calendar` + `updated_at` (re-read this round)
- M6.115 prose-only — met: per-commit E1, 8007194 touches `docs/infra/DATA.md` and nothing else; the only lane-check
  RED is the visual-baselines false positive of E2, which no prose change can cause or cure
- M6.117 caption counts the eligible sessions; pin red at Base, green at HEAD — met: rounds 1-2 (red at Base, green
  at HEAD); re-proven this round: E5 green (65 passed), E3 red under the reverted prop on the landing bytes
- M6.117 runs and drawer baselines move with the flagged fixture, in their own `tests:` commits — met: E1 (commits
  12ffd9b and 3ceb88e, both `tests:`, PNGs only); E4 (the move is the caption line, AE 807/236 re-measured)
- M6.117 every changed PNG listed under `## Visual baselines` with its reason — met: M6.117.md:43-55 lists all six
  (4 runs + 2 drawer) with reasons and AE counts matching E4
- M6.117 `make check` GREEN at HEAD — met: the lane quick-check's only RED is visual-baselines x2, the recorded
  M3.45 false positive (E2: `workflow_root` resolves reports to main, `started_task_ids` to [M6.115], whose report
  has no Visual section — unsatisfiable mid-unit, arg-process owned, 'Found, not fixed' in M6.117.md); every other
  check ok or INFO-skip, `make visual` 86 passed (round 3 E3), pin 65 passed (E5); the group gate on main reads both
  reports, and end-task runs the same rule through check_report on the M6.117 report that lists all six
- M6.117 falsifier TASK pass with the sessionCount mutation caught — met: E3 this round; rounds 1-3 (vitest pin,
  runs page, drawer shots)
- M6.117 scope: header count and strip labels untouched — met: E1, the only production line in the cumulative diff
  is RunGroupView.tsx:330

### Observations
- M6.117.md 'Found, not fixed' says visual-baselines "demands all six" — the check actually demands only the two
  changed since BASE (the 4 runs PNGs are inside 12ffd9bc); the log's FAIL count of 2 confirms. Wording only.
- The false-positive window opened when the untracked M6.115.md materialised in main: before that `read_text`
  returned '' and the check took its INFO branch ("baselines changed and the task has no report yet"), which is why
  round 1 saw GREEN. The fix belongs to arg-process (M3.45 class), not to this group.
- The round-3 scratch worktree was gone at round start (removed after land #1); recreated with
  `git worktree add --detach` plus the node_modules symlink per the skill. It is left in place for future rounds,
  its tree clean (`status --porcelain` empty), and no process is left running.

### Not reviewed
none