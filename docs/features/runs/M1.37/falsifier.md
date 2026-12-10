# M1.37 — falsifier

## Round 1 — 7afe13ea (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated, in my worktree, the sheet's From clamp, its To clamp, the AppShell effect deps
(`[pathname]` to `[]`), the Done button (removed) and the future clamp in `formatShortAge`; I expected each to turn
its test file red; the first four went red (1, 1, 1 and 2 failures), the `Math.max(0, …)` removal stayed green
(see Observations). In the browser (lane Vite on 5274, GETs to the local deployment, dev-server lock held and
released) I injected a long Sync now message and then a second upload message into the live regions at 375 and 320
in Chromium and WebKit: I expected row 1 to wrap; it did not (empty regions 0 px, header 89; with one message
the buttons stay at top 0, the message sits at 44, row 60; with both 76, header 121, scrollWidth unchanged). I
scrolled a zebra DailyTable (/wellness?range=365d, box forced to 280 px at 1280) sideways in light and dark: the
first cell stays at the box's left edge, its background equals the row's (surface / surface-muted) and
`elementFromPoint` on it hits the cell itself, the header cell included. The sheet opens with focus inside,
title "Date range", date inputs 16 px; Escape and a scrim tap close it and focus returns to the button. I reran
proof.md's script: every 375 route and the fifth-slot lines reproduce the published numbers exactly.

### Findings
none

### Done-when
- Vitest new tests red at Base — met: the implementer's per-hunk undo plus my four mutations above each go red;
  full run in my worktree: `npx vitest run` gives 50 files, 487 tests passed.
- Row 1 `flex-nowrap` class test — met in substance, not in letter: built as `flex-wrap` with a `flex-1` name and
  `basis-full` messages; the browser check above shows row 1 never wraps (it is the better reading, since a nowrap
  row could not put a message on its own line). The test asserts the name classes and says it is class-only.
- Existing tests green (App, RangePicker with `hidden sm:flex`, SyncNowButton, FitIndexUpload) — met (full run).
- Evidence at 375 both engines, every route, 320 fifth slot, 1280 equal to Base — met: rerun of the proof script
  gives sw==cw==375, sh==footer, header 89, row1 44, fifth-slot row1 44 at 375 and 320; 1280 header 89, row1 44 at
  0, nav 44. Screenshots present in `shots/`.
- No hex, no `dark:` in changed `.tsx` — met: grep over the changed files returns nothing (rc 1).
- `make check` then `make check-task` — check claimed green; check-task is the implementer's next step.
- Scope — met: 23 files, all in the Touch list; `App.test.tsx` untouched (allowed). No package, CSS, C# or
  contract change.

### Observations
- `formatShortAge`'s `Math.max(0, …)` is unobservable: a negative age already floors below 60 and returns `now`,
  so the "future instant" test cannot fail on it. Harmless.
- Below `sm` the message keeps `max-w-56`, so a long message truncates at 224 px though its line is full width.
- proof.md's Base /strength at 1280 (sh 800) against HEAD (1684) looks like Base's data not loaded at networkidle;
  it is not a header metric and does not affect the verdict.

### Not reviewed
Real announcement of the live regions by VoiceOver (only DOM and layout checked); the sheet on a physical iOS device.
