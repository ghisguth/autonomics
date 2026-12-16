# M6.51 — falsifier

## Round 1 — 76e1117f (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** I undid each fix hunk in a scratch worktree and ran the scoped suite; I expected every mutation to
redden exactly the test the claim names. Six of seven did; the seventh — forcing the close to an unconditional
`navigate(-1)`, killing the flag-less replace branch — left all six ActivityDrawer tests green, because the deep-link
test's two-entry stack makes its Back follow-up a no-op after a pop and a move to `/runs` after a replace, and both
end with the drawer closed and no `activity` in the search.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Forced the close back to unconditional `{ replace: true }` in ActivityDrawer.tsx | fix: ActivityDrawer.tsx:47 | caught: the pop test reddens (1 failed, 5 passed); restore greens |
| E2 | Dropped `{ state: { activityOpened: true } }` from the RunsPage open | fix: RunsPage.tsx:36 | caught: the RunsPage flag probe reddens (1 failed, 6 passed) |
| E3 | Dropped the state flag from the StrengthPage open | fix: StrengthPage.tsx:30 | caught: the StrengthPage flag probe reddens (1 failed, 4 passed) |
| E4 | Reverted the RunGroupView `dateButton` string to the old hover-only form | fix: RunGroupView.tsx:16 | caught: the RunGroupView entry test reddens on the `h-11`/`underline` pin |
| E5 | Reverted the StrengthRoutineView `dateButton` string | fix: StrengthRoutineView.tsx:14 | caught: the StrengthRoutineView entry test reddens on the pin |
| E6 | Reverted only the matrix-header `aria-label` to `formatShortDay` | fix: StrengthRoutineView.tsx:183 | caught: the same-day distinct-names test and the entry test redden |
| E7 | Forced the close to an unconditional `navigate(-1)`, killing the flag-less replace branch | bug class: ActivityDrawer.tsx:47-51 | escaped: all 6 ActivityDrawer tests pass; the deep-link test cannot tell replace from pop |
| E8 | Listed the changed baselines and opened all 12 old vs new | gate: visual | caught: exactly the 12 claimed PNGs change (underline + taller rows, or the same seen through the scrim); `api-error-runs` untouched, no adds or deletes |
| E9 | `grep -En '#[0-9a-fA-F]{3,}'` over the ten changed `.tsx` files | Done-when 5 | caught: empty, exit 1 |
| E10 | Full scoped suite in the scratch worktree at HEAD | Done-when 2 | caught: 109 passed (7 files) |

### Findings
1. The flag-less close branch has no guard: an unconditional `navigate(-1)` passes the whole suite, because
   `ActivityDrawer.test.tsx:99` renders `["/runs", "/runs?activity=7"]` and its Back follow-up is a no-op after a pop
   and a move to `/runs` after a replace — both end closed with no `activity` in the search — so replace and pop are
   indistinguishable — in the worktree set the `onOpenChange` body to `if (!open) { navigate(-1); }` and
   `npx vitest run src/activity/ActivityDrawer.test.tsx` prints 6 passed — smallest fix: give that test a third
   history entry (e.g. `["/summary", "/runs", "/runs?activity=7"]`) and after the existing Back click assert the page
   is still the runs page (a pathname probe or runs-only text); under pop the Back lands on `/summary` and the
   assertion reddens.

### Outside the change
none

### Done-when
- red first — met: E1–E6 each redden exactly the test the claim names when the hunk is undone, consistent with the
  claim's Base run.
- all pass incl. the pins — met: 109 passed (7 files) at HEAD (E10); pop test, deep-link test,
  `Details for 10-01 #1`/`#2` and the three `h-11`/`underline` pins present and green (the deep-link test's pin is
  the finding above).
- falsifier experiment — met: E1 re-ran the brief's experiment in my own scratch worktree: unconditional replace
  reddens the pop test, restore greens.
- `make visual` — met by inspection: the gate moved exactly as claimed (E8); I did not re-run the Playwright suite
  (expensive; the claim shows 86 passed, 0 failed).
- orphan hex — met: E9 empty, exit 1.
- `make check` then `make check-task` — met by claim: `make check` GREEN at HEAD; `check-task` runs after this round
  (the falsifier never runs it).

### Observations
- The seven `docs/images/*.png` added since BASE (dashboard-light, dashboard-dark, dashboard-phone-dark, runs,
  hypotheses, wellness-recovery, wellness-vo2) come from the README commit `f094509`, inside the given
  `413fd02..76e1117f` range but
  outside the task's commits (`b35f9aa..76e1117f`); opened all seven: metrics and dates only, no e-mail, display name,
  home path, hostname, map or route.
- The task's own diff (`7a04181..76e1117f`, three commits) touches exactly the ten in-scope `.tsx` files plus the 12
  baselines; `linkStyles.ts`, `ActivityDrawerView.tsx` and `wireContract.json` untouched.

### Not reviewed
`make check`, `make check-task` and a `make visual` re-run (expensive; claim-evidenced, gate checked by E8).

## Round 2 — bd193105 (re-check of round 1)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I re-ran round 1's escape — forced the close to an unconditional `navigate(-1)`, killing the flag-less
replace branch; I expected the round-1 gap (no test could tell replace from pop) to still hold; it does not: the new
three-entry test fails alone, its probe showing `path: /summary` where `path:/runs` is asserted, while the other six
drawer tests stay green. The five other round-1 mutations still redden exactly the tests they named, and the full
scoped suite is green at bd193105.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Forced the close to unconditional `{ replace: true }` in ActivityDrawer.tsx | fix: ActivityDrawer.tsx:47 | caught: the pop test reddens (1 failed, 6 passed); restore greens |
| E2 | Dropped `{ state: { activityOpened: true } }` from the RunsPage open | fix: RunsPage.tsx:36 | caught: the RunsPage flag probe reddens (both page suites together: 2 failed, 10 passed) |
| E3 | Dropped the state flag from the StrengthPage open | fix: StrengthPage.tsx:30 | caught: the StrengthPage flag probe reddens |
| E4 | Reverted the RunGroupView `dateButton` string to the old hover-only form | fix: RunGroupView.tsx:16 | caught: the RunGroupView entry test reddens on the `h-11`/`underline` pin |
| E5 | Reverted the StrengthRoutineView `dateButton` string | fix: StrengthRoutineView.tsx:14 | caught: the StrengthRoutineView entry test reddens on the pin |
| E6 | Reverted only the matrix-header `aria-label` to `formatShortDay` | fix: StrengthRoutineView.tsx:183 | caught: the same-day distinct-names test and the entry test redden |
| E7 | Forced the close to an unconditional `navigate(-1)` (round 1's escape) | bug class: ActivityDrawer.tsx:45-49 | caught: exactly the new deep-link test reddens (1 failed, 6 passed); under pop Back lands on `/summary`, the DOM probe prints `path: /summary` against the asserted `path:/runs` — replace and pop are now distinguishable |
| E8 | Checked out 413fd02 and ran the bd193105 test file against Base | Done-when 1; `passes-at-base:` legitimacy | caught: the new test passes at Base and only the pop test fails — the comment guards kept behaviour (brief decision 6), not the change itself |
| E9 | Full scoped suite at bd193105 | Done-when 2 | caught: 110 passed (7 files) |

### Findings
none

### Outside the change
none

### Done-when
- red first — met: E1/E8 — at Base the pop test fails (with the new test file present, only it fails); the same-day name
  test and both flag probes were shown red at Base in round 1 (E1–E6) and their code is unchanged.
- all pass incl. the pins — met: E9, 110 passed (7 files) at bd193105; the `:99` deep-link test is untouched by the fix
  diff, and the deep-link replace is now pinned by the new three-entry test, which E7 shows is a real guard.
- falsifier experiment — met: E1 re-ran the brief's experiment (unconditional replace reddens the pop test, restore
  greens).
- `make visual` — met by round 1 (there E8): no PNG changed since 76e1117f — `git diff 76e1117f..bd193105 --stat`
  touches only `registry.yaml` and `ActivityDrawer.test.tsx`; not re-run.
- orphan hex — met by round 1 (there E9): no `.tsx` changed since; not re-run.
- `make check` then `make check-task` — met by claim: bd193105 exists under the plan's each-commit-green rule; the
  falsifier never runs `check-task`.

### Observations
- The `registry.yaml` hunk (`rejections: {tests: 1}`) is process bookkeeping for the round-1 rejection, outside the ten
  in-scope files but not code; no contract, scope or baseline surface changed since round 1.

### Not reviewed
`make check`, `make check-task` and a `make visual` re-run (expensive; claim-evidenced; no visual or hex surface changed
since round 1).

## Round 3 — bd193105 (re-check of round 2)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I tried to break round 2's GO three ways: probe for tracked changes since bd193105 (E1), probe for
images the report's naming could miss (E2), and re-run round 2's escape — force the close to an unconditional
`navigate(-1)` in my worktree and run the drawer suite (E3). I expected an empty tracked diff, exactly the seven
README PNGs, and the deep-link test to redden under the mutation; all three held. No code, config or image changed
since round 2, and the end-task image gate's exact basenames, with extension, are the seven named below.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `git diff bd193105 --stat` + `git status --porcelain` (working tree vs the round-2 sha) | gate: images (no surface moved since round 2) | caught: diff empty; status shows only untracked `B013.review.md`, `reports/M6.51.md` and `runs/M6.51/` — no tracked code, config or image changed since round 2 |
| E2 | `git log --diff-filter=A 413fd02..HEAD -- docs/images/` + `ls docs/images/` | gate: images (exact basenames) | caught: exactly seven PNGs added, all from README commit `f094509`: dashboard-light.png, dashboard-dark.png, dashboard-phone-dark.png, runs.png, hypotheses.png, wellness-recovery.png, wellness-vo2.png |
| E3 | Forced the close to an unconditional `navigate(-1)` in the worktree and ran the drawer suite (round 2's escape) | bug class: ActivityDrawer.tsx:45-51 | caught: exactly the deep-link test reddens (1 failed, 6 passed) on the `path:/runs` pin — under pop Back lands on `/summary`; restored, `git status --porcelain` empty so the file is byte-identical to the green bd193105 |

### Findings
none

### Outside the change
none

### Done-when
- red first — met: round 2 (E1/E8); code unchanged since (E1).
- all pass incl. the pins — met: round 2 (E9, 110 passed, 7 files); code unchanged since (E1).
- falsifier experiment — met: round 2 (E1).
- `make visual` — met: round 1 (E8); no PNG changed since (E1, E2).
- orphan hex — met: round 1 (E9); no `.tsx` changed since (E1).
- `make check` then `make check-task` — met by claim: bd193105 is HEAD and unchanged; the falsifier never runs
  `check-task`.

### Observations
- Round 1's Observations named the seven images without the `.png` suffix; the `make end-task` image gate matches
  `os.path.basename` exactly, so this round names them with extension (E2). I opened all seven in round 1: metrics and
  dates only — no e-mail, display name, home path, hostname, map or route.

### Not reviewed
`make check`, `make check-task` and a `make visual` re-run (expensive; claim-evidenced; no tracked surface changed
since round 2).

## Round 4 — 45f9178 (image check of the README PNGs)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I tried to break the image rule at HEAD 45f91783 three ways: (E1) probe whether the seven PNGs on
disk still match README commit f094509's blobs, since a re-save or swap would show in git; (E2) open each of the
seven and scan every frame for an e-mail, a person or Garmin display name, a hostname, a URL bar or a map; (E3)
enumerate the PNG chunk types of all seven for hidden tEXt/zTXt/iTXt metadata that could carry a home path or
hostname. I expected an empty provenance diff, clean frames, and IHDR/IDAT/IEND only; all three held.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `git diff f094509..HEAD -- docs/images/` + `git status --porcelain -- docs/images/` | gate: images (provenance) | caught: both empty — the seven PNGs are byte-identical to f094509's blobs; nothing changed, moved or re-saved this round |
| E2 | opened all seven PNGs (read renders them) and scanned each frame | gate: images (AGENTS.md image rule) | caught: clean — only the app's own chrome ("Autonomics", nav tabs, "Synced · N min ago"), dates and health/training metrics; no e-mail, person/Garmin name, hostname, URL bar or map in any of the seven |
| E3 | enumerated PNG chunk types of all seven files (struct walk over the byte stream) | bug class: docs/images (hidden-metadata path into identifier leak) | caught: every file carries only IHDR/IDAT/IEND — no text chunk, so no home path, hostname or owner name hidden inside the files |

### Findings
none

### Outside the change
none

### Done-when
- red first — met: round 2 (E1/E8); no code changed since bd193105 (`git diff bd193105..HEAD --stat` shows only
  registry.yaml, reports/M6.51.md and this file).
- all pass incl. the pins — met: round 2 (E9, 110 passed, 7 files); code unchanged since.
- falsifier experiment — met: round 2 (E1).
- `make visual` — met: round 1 (E8); no baseline changed since (this round's diffs touch none).
- orphan hex — met: round 1 (E9); no `.tsx` changed since.
- `make check` then `make check-task` — met by claim: 45f9178 is HEAD; the falsifier never runs `check-task`.

### Observations
- Per-image verdicts, all seven clean under the AGENTS.md image rule: docs/images/dashboard-light.png — light
  Dashboard, Condition Green card, throttle matrix, training snapshot; chrome and metrics only.
  docs/images/dashboard-dark.png — the same frame in dark theme. docs/images/dashboard-phone-dark.png — phone-width
  dark Dashboard, same content. docs/images/hypotheses.png — Hypotheses table H1–H10b over "496 weeks · Jun 19,
  2017 · Dec 14, 2026". docs/images/runs.png — Runs tables (34 runs, 6 workout types): dates, distances, paces, HR
  only, no map. docs/images/wellness-recovery.png — HRV scatter, resting HR, readiness, body battery; the tooltip
  shows a date only. docs/images/wellness-vo2.png — VO2 max chart, phase table, ACWR chart.
- The seven PNGs come from README commit f094509, inside 413fd02..HEAD but outside the task's commits, as round 1
  noted; this round names them with the extension for the end-task image gate.

### Not reviewed
`make check`, `make check-task` and a `make visual` re-run (expensive; claim-evidenced; no code, config or image
changed since round 3).
