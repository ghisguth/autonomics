# M1.52 — falsifier

## Round 1 — c38ea5cc (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M1.52 I (1) put `legendType="circle"` back and made the nav fade unconditional
(`{true && …}`); I expected the new vitest tests to go red: 3 failed (legend "no legend icon…", AppShell "drops the
fade…" and "shows no fade when every tab fits"). (2) I removed `relative` from both strength table wrappers AND added
`expectNoSidewaysScroll` to the wellness/body family loop (those shots are clipped at 4000 px to viewport width, so a
375 px PNG proves nothing there); `make visual ONLY='strength|wellness-|body-'`: strength mobile-light/dark failed
"Expected: <= 375, Received: 568", all 16 family shots passed (no hidden overflow). (3) I removed `relative` from
`HrZonesSectionView`; `make visual ONLY=settings`: both mobile settings shots failed with scrollWidth 693, even though
the old settings-mobile baseline was 375 px wide (clipped), so the out-of-scope settings fix was needed for the Goal.
### Findings
none
### Done-when
- Every `*-mobile-*.png` is 375 px — met: `sips -g pixelWidth` on all 34 gives 375. The clipped (4000 px tall) ones
  are covered by the new assertion (pages) or by my experiment (families); unclipped scenario shots are full-page.
- Failing-on-Base test for page width and legend — met: pages.spec.ts assertion (568 on strength, 693 on settings
  without the fix); legend vitest goes red with the old `legendType`.
- Footer fits 375 px with a real-length fixture — met: fixture version `1.4.2-rc.12.build.7+<40 hex>`, env
  `Production`; strength-mobile-light shows the version wrapping inside 375 px.
- Nav scroll cue on mobile — met: `nav-more` fade, `sm:hidden`, only while `scrollLeft+clientWidth < scrollWidth-1`;
  tests fail when it is unconditional; visible at the right edge of strength-mobile-light, gone on settings (last tab).
- HRV legend colours match dot colours by status — met by removal: the teal Recharts icon is gone for status series
  (wellness-recovery-desktop-light shows "Overnight HRV ● Balanced ● Unbalanced", green/orange like the dots);
  swatches (`bg-good` etc.) and dots (`var(--good)` etc.) share the tokens.
- Report `## Visual baselines` lists each changed PNG — not checkable yet (no report); 60 PNGs changed in c38ea5cc
  (a baseline-only commit), consistent with footer text (every unclipped page), nav fade (mobile pages not on the
  last tab), strength width, HRV legend (recovery family). `make end-task` enforces the listing.
- `make check`, `make visual`, `make check-task` — check/visual claimed green; check-task runs after this round.
### Observations
- `HrZonesSectionView.tsx` (settings/) is outside the Touch list; justified by the Goal ("every M1 page"), and my
  experiment shows settings was 693 px at Base. The report should say so.
- The 34-at-375 `sips` check alone is weak evidence for pages taller than 4000 px (clip forces viewport width); the
  family loop in pages.spec.ts has no `expectNoSidewaysScroll`. Adding it there would be cheap (it passes today).
- The "keeps the series colour legend icon" test passes at Base too (a guard, not a red test); fine.
### Not reviewed
Every one of the 60 PNGs individually (opened strength-mobile old/new and wellness-recovery-desktop new); dark theme.
