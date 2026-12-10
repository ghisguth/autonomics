# M1.28 — falsifier

## Round 1 — 5a97f7d (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I reverted AppShell.tsx and RangePicker.tsx to BASE in my worktree and re-measured with headless
Chrome (CDP, vite dev on 5274, no API); I expected nav 0 and overflow at 375; BASE gave nav 0, layout width 436, HEAD
gave nav 343 / scrollWidth 375 / picker 343 on its own line / controls 44 px, and 640, 800, 1280 px were
byte-identical between BASE and HEAD; reverting only AppShell.tsx left nav width 0 (so both halves are needed), and
neutering `h-11 sm:h-9` turned the new vitest red (1 failed, 95 passed).

### Findings
none

### Done-when
- Below sm the row wraps, picker on its own full-width line under the tabs, touch targets h-11; sm and up unchanged —
  met: 375x812 HEAD nav [w 343, top 84, bottom 128], picker group [w 343, top 128], select 343x44, From/To 167.5x44
  sharing a line at top 184; 639 px same shape (607 wide). 640/800/1280 px: nav 188/348/700, picker 404 on the nav row,
  controls 36 px, header height 89, identical to BASE. Every header control (Sync now, Upload, theme, 7 tabs, select,
  dates) is 44 px tall at 375.
- Rendered proof at 375 and 1280, nav > 0, scrollWidth == innerWidth, numbers and screenshots in the run dir — met:
  re-measured 375 (375/375, nav 343) and 1280 (1280/1280, nav 700), matching `proof.md`; `/settings` (no picker)
  375/375 nav 343. `after-375.png` and `after-1280.png` present.
- Vitest for the class changes — met: "wraps below sm ..." asserts the group and control classes; mutating the h-11
  class makes it fail. It is weak in jsdom, as claimed.
- make check, falsifier, check-task, report, end-task — the implementer's remaining steps; not mine to run.

### Observations
- The vitest covers only RangePicker; the AppShell half (nav `w-full flex-none` / `sm:flex-1`, row `flex-wrap`) has no
  jsdom guard, and reverting it alone reproduces nav width 0 at 375. The rendered proof covers it; the M3 visual
  baseline is meant to pin it.
- Measurements were taken without the API (error cards); a long StatusBar text with live data was not exercised, but
  its row already wraps.

### Not reviewed
Live data in the StatusBar row; page bodies (charts, tables) at 375, which are outside this task's scope.
