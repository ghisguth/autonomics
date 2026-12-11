# M4.21 — falsifier

## Round 1 — 82338d16 (first pass)
**CODE:** GO
**Class:** -
**TASK:** NO-GO
**Experiment:** I wrote a throwaway property test (untracked, in `worktrees/falsify-M4.21`, deleted after) that runs
`shiftRange` over 754 custom ranges (lengths 1, 2, 7, 28-31, 89-91, 180, 365, 366; ends from today-400 to today in
7-day steps, today 2026-11-18) against an independent oracle: back = same length ending the day before `from`, always
custom; forward = same length, `to = min(to + L, today)`, preset exactly when it ends today and L is in
`RANGE_PRESETS`, and back-then-forward from every preset returns that preset. I expected an off-by-one at the clamp
or a preset leaking into a back step. Nothing broke: `Tests 1 passed (1)`. A separate per-hunk mutation script
(clamp removed, preset return removed, `>=` changed to `>` on Next disabled, `activeKey` dropped from the
`useEdgeFade` deps) was blocked by the permission classifier and not run any other way, so the implementer's
hunk-undo claim is not reproduced here.
### Findings
1. Done-when "Phone check at 375 px in both themes on the local deploy (screenshots in `/tmp`, described in the
   report)" is not met. The report says "not measured (no deploy in lane)" and gives a baseline estimate
   (about y=235 px in `pages.spec.ts/wellness-mobile-light.png`) instead. I checked that estimate in the baseline
   (VO2 max title at about 118 of 2000 display px x 1.99 = about 235 px) and it is plausible, but it is not the item
   the brief asks for. — `grep -n "Phone check" docs/features/reports/M4.21.md` — smallest fix: deploy locally
   (orchestrator), take 375 px light and dark shots into `/tmp`, and record where the first Wellness Load chart
   starts against 683 px.
### Done-when
- h1s sr-only — met: `git grep -n '<h1'` shows 7 `className="sr-only"`, and `Pages.tsx:6` stays visible. `App.test`
  `it.each` checks the class is exactly `sr-only` and the level-1 name. An sr-only h1 is absolutely positioned, so it
  adds no `gap-6` in the flex column (the new baselines show the gap gone).
- FamilyTabs one row — met: `flex-nowrap overflow-x-auto`, a hidden scrollbar, `shrink-0 whitespace-nowrap h-11`,
  underlined from `sm` (body-desktop-light baseline), the fade via `useEdgeFade`, which the nav also uses (old code
  removed from AppShell, no copy), and `role`/`aria-label`/`aria-pressed` unchanged. Tests: FamilyTabs.test (class,
  scrollIntoView on mount and on value change, fade on and off).
- Date stepper — met: aria-labels exact, both sides (RangePicker sm+, RangeSheet h-11 w-11), Next disabled at
  `to >= today`, a pure `shiftRange(range, direction, today)` with no `new Date()`, written via `withPreset` or
  `withCustomRange` in `useRangeShift`. The oracle experiment above confirms the arithmetic and the preset round trip.
- Footer gone, System status card — met: no `<footer`; ServiceInfo is an `h2` "System status" card after
  `ReprocessSection` and in the loading and error states (three SettingsPage tests); the Synced chip is untouched.
- Focus-visible rings — met for nav links, FamilyTabs, stepper, sheet trigger, picker inputs, sheet presets and close
  buttons, and the header buttons (Sync, Upload, Export, Theme, Reauth); no index.css change.
- Tests listed in the brief — present. Vitest on the touched areas: `Test Files 21 passed (21)`,
  `Tests 234 passed (234)` (I re-ran this; the 683 total is the implementer's figure).
- Visual baselines — met: 68 PNGs changed (all 42 pages, 24 scenarios and 2 interactions, so no unchanged shot needs
  an explanation), all in the accept commit alone, and all 68 named one per line under `## Visual baselines`
  (scripted comm: none missing). I opened old and new wellness-mobile-light, the new settings-mobile-dark and the new
  body-desktop-light: h1 gone, one-row tabs, stepper with Next greyed, underline tabs on desktop, no footer, matching
  the report's reasons.
- Phone check on the local deploy — NOT met (Finding 1).
- `make check` / `make check-task` — check claimed green; check-task pending (runs after the stamp by design).
### Observations
- range.test "a forward step ends today as a preset when the length is one": the first assertion covers a one-day
  step that does not reach today, so the name misreads. Informational.
- Like the nav fade, the FamilyTabs fade is `sm:hidden`, so a desktop window narrow enough to cut the tabs shows no
  cue. This follows the nav and the brief's phone focus.
- The GarminLoginOverlay close button and the ExportMenu items have no `focus-visible` classes. They are not header
  buttons and the brief does not name them.
### Not reviewed
- Per-hunk mutation runs (blocked by the permission classifier; see Experiment). New tests were not re-run at BASE.
- Dark and scenario baselines beyond the three opened; `make visual` not re-run.

## Round 2 — 82338d16 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-checked the only round-1 defect, the missing phone check, by opening the implementer's local-deploy
shots instead of trusting the report line. In `/tmp/m421-shots/wellness-family-load-light.png` (375x812) I expected
the first Load balance chart to start near the claimed 253 px. The "Aerobic low" card's top edge is at about y=253:
it matches. I also expected no visible h1 and one-row tabs: confirmed (stepper row, then one scrolling tab row cut
at "HRV an…", then the chart). `settings-dark.png` shows no visible h1 under the nav. HEAD is unchanged
(`git rev-parse --short=8 HEAD` → 82338d16), so the round-1 CODE review stands. The blocked mutation runs remain
unreproduced (see Round 1).
### Findings
none
### Done-when
- Phone check at 375 px in both themes on the local deploy — met: 16 shots (8 pages, light and dark) in
  `/tmp/m421-shots`, none in git (`git status` shows only the report and runs dir as untracked docs). The report
  (Proof, lines 24-29) gives 253 px against 683 px, which matches the shot.
- All other items — as in Round 1.
### Observations
- The shots are viewport-only (812 px tall), so the report's "Settings ends with the System status card" and "no
  footer" are not visible in them. Both are proven by the vitest tests (SettingsPage.test, App.test, AppShell.test)
  and the baselines, so nothing is missing.
### Not reviewed
- Light and dark shots other than the two opened. Mutation runs (as in Round 1).
