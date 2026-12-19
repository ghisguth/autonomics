# M6.120 — falsifier

## Round 1 — 49d5028a (first pass)
**CODE:** n/a (T1)
**Class:** tests
**TASK:** NO-GO
**Experiment:** I mutated `AppShell.tsx:57` from `{showRange && (` to `{true && (` in scratch `W`; I expected
`AppShell.test.tsx` to go red on `/settings`; all 12 tests passed (exit 0) because the test checks only the mobile
`Change date range` button, not the desktop `Range` group.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Mutated `AppShell.tsx:57` `{showRange && (` to `{true && (`; ran `npx vitest run src/shell/AppShell.test.tsx` | fix: AppShell.tsx:57 | escaped: 12 passed, 0 failed (exit 0); test asserts only `Change date range` absent on `/settings`, not `group` `"Range"` |
| E2 | Restored `sm:flex-nowrap` on `AppShell.tsx:39`; ran `npx vitest run src/shell/AppShell.test.tsx` | Done-when 1 | caught: 1 failed (`not.toHaveClass("sm:flex-nowrap")` at `AppShell.test.tsx:78`) |
| E3 | Replaced `sm:w-auto sm:max-w-full sm:shrink-0` with `sm:flex-1` on `AppShell.tsx:40`; ran `npx vitest run src/shell/AppShell.test.tsx` | Done-when 2 | caught: 1 failed (`toHaveClass` nav wrapper at `AppShell.test.tsx:79`) |
| E4 | Dropped `ml-auto` from picker wrapper on `AppShell.tsx:58`; ran `npx vitest run src/shell/AppShell.test.tsx` | Done-when 1 | caught: 1 failed (`toHaveClass("ml-auto", "hidden", "sm:block")` at `AppShell.test.tsx:85`) |
| E5 | Decoded all 46 changed PNG baselines vs `b99356eb` and checked dims, top rows, and PNG text chunks | gate: visual-baselines | caught: 45 MOD desktop PNGs match expected `dh` (`-44` or `0` on capped/min-h-screen/non-range) and `texts=[]`; 1 ADD `dashboard-wrapped-desktop-light.png` is `960x1669`, `texts=[]` |
| E6 | Checked other paths into header/range layout bug (`AppShell.tsx:64-68` mobile `RangeSheet` untouched; non-range routes `/settings`, `/hypotheses` via `showRange` at `AppShell.tsx:57`; banner routes) | bug class: AppShell.tsx | escaped: desktop `{showRange && (` path has no `AppShell.test.tsx` assertion (same as E1); mobile `RangeSheet` and banner rows intact |
### Findings
1. `AppShell.tsx:57` (`{showRange && (`) is an added branch line whose mutation to `{true && (` escapes
   `AppShell.test.tsx` — `npx vitest run src/shell/AppShell.test.tsx` in scratch `W` passed 12/12 (exit 0) —
   smallest fix: add `expect(screen.queryByRole("group", { name: "Range" })).not.toBeInTheDocument();` on `/settings`
   in `src/Autonomics/ClientApp/src/shell/AppShell.test.tsx:65` (with red proof against `{true && (`).
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | Not opened visually; row diff `1280x3807->1280x3763`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| interactions.spec.ts/activity-strength-desktop-light.png | Not opened visually; row diff `1280x1636->1280x1592`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| interactions.spec.ts/garmin-login-desktop-light.png | Opened; modal centered, inline RangePicker level with tabs below expired banner, no PII | right: clean inline header, modal intact |
| interactions.spec.ts/strip-day-tags-desktop-light.png | Opened; inline RangePicker level with tabs, tag pills and strip aligned, no PII | right: clean inline header, body shifted cleanly |
| interactions.spec.ts/sync-details-desktop-light.png | Opened; popover right-aligned, inline RangePicker level with tabs, no PII | right: clean inline header, popover intact |
| pages.spec.ts/body-desktop-dark.png | Not opened visually; row diff `1280x2354->1280x2310`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/body-desktop-light.png | Opened; inline RangePicker beside tabs, Scale/Tape sub-nav and charts aligned, no PII | right: clean inline header and sub-nav |
| pages.spec.ts/body-tape-desktop-light.png | Not opened visually; row diff `1280x1566->1280x1522`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/dashboard-desktop-dark.png | Opened; 2-row header, all 8 tabs unclipped, RangePicker right-aligned and vertically centered, no PII | right: inline desktop dark layout clean |
| pages.spec.ts/dashboard-desktop-light.png | Opened; 2-row header, all 8 tabs unclipped, RangePicker right-aligned and vertically centered, no PII | right: inline desktop light layout clean |
| pages.spec.ts/dashboard-wrapped-desktop-light.png | Opened (960x800); tabs on row 2 unclipped, RangePicker wrapped right-aligned on row 3, clean gap, no PII | right: clean wrapped desktop layout |
| pages.spec.ts/hypotheses-desktop-dark.png | Not opened visually; row diff `1280x969->1280x969`, `dh=0`, `top_same=59`, `changed_new=[59..87]`, `texts=[]` | right: nav tab spacing only, no RangePicker |
| pages.spec.ts/hypotheses-desktop-light.png | Opened; tabs slightly tighter, no RangePicker, table intact, no PII | right: non-range route omits picker |
| pages.spec.ts/runs-desktop-dark.png | Not opened visually; row diff `1280x3807->1280x3763`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/runs-desktop-light.png | Opened; inline RangePicker level with tabs, run tables aligned below, no PII | right: clean inline header and tables |
| pages.spec.ts/settings-desktop-dark.png | Not opened visually; row diff `1280x4000->1280x4000`, `dh=0`, `top_same=59`, `changed_new=[59..87]`, `texts=[]` | right: nav tab spacing only, no RangePicker |
| pages.spec.ts/settings-desktop-light.png | Opened; tabs slightly tighter, no RangePicker, form layout intact, no PII | right: non-range route omits picker |
| pages.spec.ts/strength-desktop-dark.png | Not opened visually; row diff `1280x1636->1280x1592`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/strength-desktop-light.png | Opened; inline RangePicker level with tabs, strength matrix intact, no PII | right: clean inline header and cards |
| pages.spec.ts/summary-desktop-dark.png | Not opened visually; row diff `1280x2105->1280x2061`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/summary-desktop-light.png | Opened; inline RangePicker level with tabs, digest and charts intact, no PII | right: clean inline header and rollups |
| pages.spec.ts/wellness-acclimation-desktop-light.png | Not opened visually; row diff `1280x3782->1280x3738`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/wellness-activity-desktop-light.png | Not opened visually; row diff `1280x4000->1280x4000`, `dh=0` (capped), `top_same=48`, `texts=[]` | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-desktop-dark.png | Not opened visually; row diff `1280x4000->1280x4000`, `dh=0` (capped), `top_same=48`, `texts=[]` | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-desktop-light.png | Opened; inline RangePicker level with tabs, family tabs and charts aligned, no PII | right: clean inline header and charts |
| pages.spec.ts/wellness-load-desktop-light.png | Not opened visually; row diff `1280x4000->1280x4000`, `dh=0` (capped), `top_same=48`, `texts=[]` | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-recovery-desktop-light.png | Not opened visually; row diff `1280x4000->1280x4000`, `dh=0` (capped), `top_same=48`, `texts=[]` | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-sleep-desktop-light.png | Not opened visually; row diff `1280x4000->1280x4000`, `dh=0` (capped), `top_same=48`, `texts=[]` | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-vitals-desktop-light.png | Not opened visually; row diff `1280x4000->1280x4000`, `dh=0` (capped), `top_same=48`, `texts=[]` | right: capped full-page shifted up 44 px |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | Not opened visually; row diff `1280x893->1280x849`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | Opened; inline RangePicker level with tabs, error card aligned cleanly below, no PII | right: clean inline header and error card |
| scenarios.spec.ts/api-error-runs-desktop-dark.png | Not opened visually; row diff `1280x800->1280x800`, `dh=0` (min-h-screen), `top_same=48`, `texts=[]` | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/api-error-runs-desktop-light.png | Not opened visually; row diff `1280x800->1280x800`, `dh=0` (min-h-screen), `top_same=48`, `texts=[]` | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-body-tape-desktop-light.png | Not opened visually; row diff `1280x800->1280x800`, `dh=0` (min-h-screen), `top_same=48`, `texts=[]` | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | Not opened visually; row diff `1280x917->1280x873`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | Opened; inline RangePicker level with tabs, empty state cards clean, no PII | right: clean inline header and empty state |
| scenarios.spec.ts/empty-summary-desktop-dark.png | Not opened visually; row diff `1280x800->1280x800`, `dh=0` (min-h-screen), `top_same=48`, `texts=[]` | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-summary-desktop-light.png | Not opened visually; row diff `1280x800->1280x800`, `dh=0` (min-h-screen), `top_same=48`, `texts=[]` | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-wellness-desktop-dark.png | Not opened visually; row diff `1280x947->1280x903`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/empty-wellness-desktop-light.png | Not opened visually; row diff `1280x947->1280x903`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | Not opened visually; row diff `1280x1106->1280x1062`, `dh=-44`, `top_same=93`, `texts=[]` | right: banner intact, header shrank 44 px |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | Opened; expired banner above inline tabs+RangePicker row, no clipping, no PII | right: clean banner and inline header |
| scenarios.spec.ts/offline-dashboard-desktop-dark.png | Not opened visually; row diff `1280x1094->1280x1050`, `dh=-44`, `top_same=81`, `texts=[]` | right: banner intact, header shrank 44 px |
| scenarios.spec.ts/offline-dashboard-desktop-light.png | Opened; offline banner above inline tabs+RangePicker row, no clipping, no PII | right: clean banner and inline header |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Not opened visually; row diff `1280x1061->1280x1017`, `dh=-44`, `top_same=48`, `texts=[]` | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Opened; Condition Red banner clean below inline tabs+RangePicker row, no PII | right: clean inline header and red state |
### Outside the change
none
### Done-when
- `AppShell.tsx` places `RangePicker` inline on tabs row, wraps on narrow widths, keeps nav unshrunk, mobile unchanged —
  met: diff checked (`AppShell.tsx:39-61`), E2/E3/E4 caught in `AppShell.test.tsx`, visually verified in
  light/dark/wrapped PNGs
- `AppShell.test.tsx` locks layout classes with red proof — NOT met: `AppShell.tsx:57` `{showRange && (` escaped
  `AppShell.test.tsx` (E1)
- Visual proof and baselines at 1280 px and narrower wrapped width — met: `dashboard-desktop-light.png` (`1280x1017`),
  `dashboard-wrapped-desktop-light.png` (`960x1669`), `pages.spec.ts:51-64`
- `make check`, targeted vitest, falsifier GO stamped, `make check-task`, `make end-task` — pending: unit-test fix for
  E1, re-check, stamp, `check-task`, report
### Observations
- `sm:gap-0` (`AppShell.tsx:41`) and `sm:px-2.5` (`AppShell.tsx:48`) are covered visually by
  `dashboard-desktop-light.png` but not asserted directly in `AppShell.test.tsx`.
- In `dashboard-wrapped-desktop-light.png` the active tab blue underline sits directly above the wrapped `RangePicker`
  row with comfortable breathing room; the layout looks clean.
- Tool call cap (40) reached before visually opening the remaining 28 baseline PNGs (dark twins and extra sub-pages);
  all 28 were checked programmatically for dimensions, `dh`, top rows, and zero PNG text metadata chunks.
### Not reviewed
- Visual pixel inspection of the 28 baseline PNGs marked "Not opened visually" above (checked via row/metadata diff
  only).
- Re-running Playwright viewport sweep (`1152/1100/1024/768/640/375`) and `make visual` against mutated `{true && (`
  (hit tool-call cap).

## Round 2 — c81e4548 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-applied E1 (`AppShell.tsx:57` `{showRange && (` to `{true && (`) in scratch `W` at `c81e4548`; I
expected `AppShell.test.tsx` to go red on `/settings`; it failed (1 failed, 11 passed, exit 1) at
`AppShell.test.tsx:68` (`queryByRole("group", { name: "Range" })` was in the document).
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Re-applied `{showRange && (` to `{true && (` at `AppShell.tsx:57`; ran `npx vitest run src/shell/AppShell.test.tsx` | fix: AppShell.tsx:57 | caught: 1 failed (`AppShell.test.tsx:68` `group` `"Range"` found on `/settings`) |
| E2 | Mutated `{showRange && (` to `{false && (` at `AppShell.tsx:57`; ran `npx vitest run src/shell/AppShell.test.tsx` | Done-when 2 | caught: 2 failed (`AppShell.test.tsx:63` and `:76` `group` `"Range"` missing on `/`) |
| E3 | Re-checked other paths into header/range layout (`AppShell.tsx:57` desktop `Range` group, `:64-68` mobile `RangeSheet`, non-range `/settings`) | bug class: AppShell.tsx | caught: desktop `showRange` on `/` and `/settings` now locked by `AppShell.test.tsx:63` and `:68` |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | Unchanged since Round 1 (`1280x3763`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| interactions.spec.ts/activity-strength-desktop-light.png | Unchanged since Round 1 (`1280x1592`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| interactions.spec.ts/garmin-login-desktop-light.png | Unchanged since Round 1; opened Round 1, modal centered, inline RangePicker clean | right: clean inline header, modal intact |
| interactions.spec.ts/strip-day-tags-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker clean, strip aligned | right: clean inline header, body shifted cleanly |
| interactions.spec.ts/sync-details-desktop-light.png | Unchanged since Round 1; opened Round 1, popover right-aligned, header clean | right: clean inline header, popover intact |
| pages.spec.ts/body-desktop-dark.png | Unchanged since Round 1 (`1280x2310`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/body-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker and sub-nav aligned | right: clean inline header and sub-nav |
| pages.spec.ts/body-tape-desktop-light.png | Unchanged since Round 1 (`1280x1522`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/dashboard-desktop-dark.png | Unchanged since Round 1; opened Round 1, 2-row header, all 8 tabs unclipped | right: inline desktop dark layout clean |
| pages.spec.ts/dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, 2-row header, all 8 tabs unclipped | right: inline desktop light layout clean |
| pages.spec.ts/dashboard-wrapped-desktop-light.png | Unchanged since Round 1; opened Round 1 (`960x1669`), wrapped right-aligned picker | right: clean wrapped desktop layout |
| pages.spec.ts/hypotheses-desktop-dark.png | Unchanged since Round 1 (`1280x969`, `dh=0`, `top_same=59`, `texts=[]`) | right: nav tab spacing only, no RangePicker |
| pages.spec.ts/hypotheses-desktop-light.png | Unchanged since Round 1; opened Round 1, no RangePicker, table intact | right: non-range route omits picker |
| pages.spec.ts/runs-desktop-dark.png | Unchanged since Round 1 (`1280x3763`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/runs-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker level with tabs | right: clean inline header and tables |
| pages.spec.ts/settings-desktop-dark.png | Unchanged since Round 1 (`1280x4000`, `dh=0`, `top_same=59`, `texts=[]`) | right: nav tab spacing only, no RangePicker |
| pages.spec.ts/settings-desktop-light.png | Unchanged since Round 1; opened Round 1, no RangePicker, form intact | right: non-range route omits picker |
| pages.spec.ts/strength-desktop-dark.png | Unchanged since Round 1 (`1280x1592`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/strength-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, matrix intact | right: clean inline header and cards |
| pages.spec.ts/summary-desktop-dark.png | Unchanged since Round 1 (`1280x2061`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/summary-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, rollups intact | right: clean inline header and rollups |
| pages.spec.ts/wellness-acclimation-desktop-light.png | Unchanged since Round 1 (`1280x3738`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/wellness-activity-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-desktop-dark.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, charts aligned | right: clean inline header and charts |
| pages.spec.ts/wellness-load-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-recovery-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-sleep-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-vitals-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x849`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, error card clean | right: clean inline header and error card |
| scenarios.spec.ts/api-error-runs-desktop-dark.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/api-error-runs-desktop-light.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-body-tape-desktop-light.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x873`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, empty state clean | right: clean inline header and empty state |
| scenarios.spec.ts/empty-summary-desktop-dark.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-summary-desktop-light.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-wellness-desktop-dark.png | Unchanged since Round 1 (`1280x903`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/empty-wellness-desktop-light.png | Unchanged since Round 1 (`1280x903`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x1062`, `dh=-44`, `top_same=93`, `texts=[]`) | right: banner intact, header shrank 44 px |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, expired banner above inline row | right: clean banner and inline header |
| scenarios.spec.ts/offline-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x1050`, `dh=-44`, `top_same=81`, `texts=[]`) | right: banner intact, header shrank 44 px |
| scenarios.spec.ts/offline-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, offline banner above inline row | right: clean banner and inline header |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x1017`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, Condition Red banner clean | right: clean inline header and red state |
### Outside the change
none
### Done-when
- `AppShell.tsx` places `RangePicker` inline on tabs row, wraps on narrow widths, keeps nav unshrunk, mobile unchanged —
  met: diff checked (`AppShell.tsx:39-61`), Round 1 E2/E3/E4 and Round 2 E1/E2 caught, visually verified
- `AppShell.test.tsx` locks layout classes with red proof — met: `npx vitest run src/shell/AppShell.test.tsx` passed
  12/12 at `c81e4548`; E1 (`{true && (`) and E2 (`{false && (`) both caught at `AppShell.test.tsx:68` and `:63`
- Visual proof and baselines at 1280 px and narrower wrapped width — met: `dashboard-desktop-light.png` (`1280x1017`),
  `dashboard-wrapped-desktop-light.png` (`960x1669`), `pages.spec.ts:51-64`
- `make check`, targeted vitest, falsifier GO stamped, `make check-task`, `make end-task` — pending: stamp,
  `check-task`, report
### Observations
- `sm:gap-0` (`AppShell.tsx:41`) and `sm:px-2.5` (`AppShell.tsx:48`) are covered visually by
  `dashboard-desktop-light.png` rather than asserted directly in `AppShell.test.tsx`.
### Not reviewed
- Visual pixel inspection of the 28 baseline PNGs marked unchanged/not opened visually in Round 1 (checked via
  row/metadata diff only).

## Round 3 — 357289df (re-check of round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I mutated `src/Autonomics/ClientApp/src/shell/AppShell.tsx:48` (inverted `isActive` to `!isActive` and
separately dropped `sm:px-2.5`) and `:41` (dropped `sm:gap-0`) in scratch `W` at `357289df`; I expected
`AppShell.test.tsx` to go red; every mutation failed (1 failed, 11 passed, exit 1) on the new assertions.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Inverted `isActive` to `!isActive` on `src/Autonomics/ClientApp/src/shell/AppShell.tsx:48`; ran `npx vitest run src/shell/AppShell.test.tsx` | fix: src/Autonomics/ClientApp/src/shell/AppShell.tsx:48 | caught: 1 failed (`AppShell.test.tsx:84` Dashboard missing `border-brand`) |
| E2 | Dropped `sm:px-2.5` on `src/Autonomics/ClientApp/src/shell/AppShell.tsx:48`; ran `npx vitest run src/shell/AppShell.test.tsx` | Done-when 2 | caught: 1 failed (`AppShell.test.tsx:84` Dashboard missing `sm:px-2.5`) |
| E3 | Dropped `sm:gap-0` on `src/Autonomics/ClientApp/src/shell/AppShell.tsx:41` (with `sm:px-2.5` dropped); ran `npx vitest run src/shell/AppShell.test.tsx` | fix: src/Autonomics/ClientApp/src/shell/AppShell.tsx:41 | caught: 1 failed (`AppShell.test.tsx:83` nav missing `sm:gap-0`) |
| E4 | Checked all added branch lines (`AppShell.tsx:48` ternary locked here; `:57` `showRange` locked in Round 2 E1/E2; `:64-68` `RangeSheet` untouched) | bug class: src/Autonomics/ClientApp/src/shell/AppShell.tsx | caught: active/inactive border ternary and `showRange` desktop path both caught by `AppShell.test.tsx` |
### Findings
none
### Baselines
| Shot | What the defect looks like here | Judgement |
| :-- | :-- | :-- |
| interactions.spec.ts/activity-run-desktop-light.png | Unchanged since Round 1 (`1280x3763`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| interactions.spec.ts/activity-strength-desktop-light.png | Unchanged since Round 1 (`1280x1592`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| interactions.spec.ts/garmin-login-desktop-light.png | Unchanged since Round 1; opened Round 1, modal centered, inline RangePicker clean | right: clean inline header, modal intact |
| interactions.spec.ts/strip-day-tags-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker clean, strip aligned | right: clean inline header, body shifted cleanly |
| interactions.spec.ts/sync-details-desktop-light.png | Unchanged since Round 1; opened Round 1, popover right-aligned, header clean | right: clean inline header, popover intact |
| pages.spec.ts/body-desktop-dark.png | Unchanged since Round 1 (`1280x2310`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/body-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker and sub-nav aligned | right: clean inline header and sub-nav |
| pages.spec.ts/body-tape-desktop-light.png | Unchanged since Round 1 (`1280x1522`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/dashboard-desktop-dark.png | Unchanged since Round 1; opened Round 1, 2-row header, all 8 tabs unclipped | right: inline desktop dark layout clean |
| pages.spec.ts/dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, 2-row header, all 8 tabs unclipped | right: inline desktop light layout clean |
| pages.spec.ts/dashboard-wrapped-desktop-light.png | Unchanged since Round 1; opened Round 1 (`960x1669`), wrapped right-aligned picker | right: clean wrapped desktop layout |
| pages.spec.ts/hypotheses-desktop-dark.png | Unchanged since Round 1 (`1280x969`, `dh=0`, `top_same=59`, `texts=[]`) | right: nav tab spacing only, no RangePicker |
| pages.spec.ts/hypotheses-desktop-light.png | Unchanged since Round 1; opened Round 1, no RangePicker, table intact | right: non-range route omits picker |
| pages.spec.ts/runs-desktop-dark.png | Unchanged since Round 1 (`1280x3763`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/runs-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker level with tabs | right: clean inline header and tables |
| pages.spec.ts/settings-desktop-dark.png | Unchanged since Round 1 (`1280x4000`, `dh=0`, `top_same=59`, `texts=[]`) | right: nav tab spacing only, no RangePicker |
| pages.spec.ts/settings-desktop-light.png | Unchanged since Round 1; opened Round 1, no RangePicker, form intact | right: non-range route omits picker |
| pages.spec.ts/strength-desktop-dark.png | Unchanged since Round 1 (`1280x1592`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/strength-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, matrix intact | right: clean inline header and cards |
| pages.spec.ts/summary-desktop-dark.png | Unchanged since Round 1 (`1280x2061`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/summary-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, rollups intact | right: clean inline header and rollups |
| pages.spec.ts/wellness-acclimation-desktop-light.png | Unchanged since Round 1 (`1280x3738`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| pages.spec.ts/wellness-activity-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-desktop-dark.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, charts aligned | right: clean inline header and charts |
| pages.spec.ts/wellness-load-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-recovery-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-sleep-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| pages.spec.ts/wellness-vitals-desktop-light.png | Unchanged since Round 1 (`1280x4000`, `dh=0` capped, `top_same=48`, `texts=[]`) | right: capped full-page shifted up 44 px |
| scenarios.spec.ts/api-error-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x849`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/api-error-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, error card clean | right: clean inline header and error card |
| scenarios.spec.ts/api-error-runs-desktop-dark.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/api-error-runs-desktop-light.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-body-tape-desktop-light.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x873`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/empty-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, inline RangePicker, empty state clean | right: clean inline header and empty state |
| scenarios.spec.ts/empty-summary-desktop-dark.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-summary-desktop-light.png | Unchanged since Round 1 (`1280x800`, `dh=0` min-h-screen, `top_same=48`, `texts=[]`) | right: viewport-tall page, zero metadata PII |
| scenarios.spec.ts/empty-wellness-desktop-dark.png | Unchanged since Round 1 (`1280x903`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/empty-wellness-desktop-light.png | Unchanged since Round 1 (`1280x903`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x1062`, `dh=-44`, `top_same=93`, `texts=[]`) | right: banner intact, header shrank 44 px |
| scenarios.spec.ts/garmin-expired-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, expired banner above inline row | right: clean banner and inline header |
| scenarios.spec.ts/offline-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x1050`, `dh=-44`, `top_same=81`, `texts=[]`) | right: banner intact, header shrank 44 px |
| scenarios.spec.ts/offline-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, offline banner above inline row | right: clean banner and inline header |
| scenarios.spec.ts/red-day-dashboard-desktop-dark.png | Unchanged since Round 1 (`1280x1017`, `dh=-44`, `top_same=48`, `texts=[]`) | right: header shrank 44 px, zero metadata PII |
| scenarios.spec.ts/red-day-dashboard-desktop-light.png | Unchanged since Round 1; opened Round 1, Condition Red banner clean | right: clean inline header and red state |
### Outside the change
none
### Done-when
- `AppShell.tsx` places `RangePicker` inline on tabs row, wraps on narrow widths, keeps nav unshrunk, mobile unchanged —
  met: diff checked (`AppShell.tsx:39-61`), Round 1 E2/E3/E4, Round 2 E1/E2, Round 3 E1/E2/E3 caught
- `AppShell.test.tsx` locks layout classes with red proof — met: `npx vitest run src/shell/AppShell.test.tsx` passed
  12/12 at `357289df`; lines 41, 48, and 57 mutations all caught
- Visual proof and baselines at 1280 px and narrower wrapped width — met: `dashboard-desktop-light.png` (`1280x1017`),
  `dashboard-wrapped-desktop-light.png` (`960x1669`), `pages.spec.ts:51-64`
- `make check`, targeted vitest, falsifier GO stamped, `make check-task`, `make end-task` — pending: stamp,
  `check-task`, report
### Observations
none
### Not reviewed
- Visual pixel inspection of the 28 baseline PNGs marked unchanged/not opened visually in Round 1 (checked via
  row/metadata diff only).
