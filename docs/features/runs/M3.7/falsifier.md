# M3.7 — falsifier

## Round 1 — c8036289 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** GO
**Experiment:** In my worktree `falsify-M3.7` I (a) added `extraKey: 1` to the `strength` fixture, which I expected to
turn the wire-contract test red: `npx vitest run visual` failed 1 of 17 ("keys extraKey,... differ from
StrengthResponse") in four scenarios; (b) deleted `pages.spec.ts/settings-mobile-dark.png` and made the `load`
family's wellness route drop its first metric, then ran `ONLY='settings|wellness-load' make visual`, expecting a
missing-snapshot failure and an unmapped request: exit 2, "A snapshot doesn't exist at .../settings-mobile-dark.png"
and "every request must be answered by a fixture" on both wellness-load shots; (c) made `themeOf` always return
light and ran `ONLY=dashboard make visual`, expecting every dark baseline to fail: 8 of 16 failed (all the `*-dark`
ones), 8 light passed. The harness and the tests held. The one failure is in the fixture data (finding 1).

### Findings
1. The normal dashboard baseline shows a throttle state the product can never produce. `fixtures/throttle.ts` decides
   `const red = fired >= 2 && date !== defaultRange.to`. This diff touched that line. ANALYTICS.md §Condition says
   Red when the HRV signal fires, or when both sleep and readiness fire, and `shortSleep` never makes Red. So the
   frozen day of the `normal` scenario shows **Condition Green with HRV Fired and Readiness Fired**
   (`baselines/pages.spec.ts/dashboard-desktop-light.png`, and the same in the other three projects). The history
   heatmap also has HRV-only fired days drawn Green, and days where short sleep is one of two fired signals drawn Red.
   The brief asks for fixtures that look like production, and the reference baseline of the main page shows an
   impossible verdict. Every later product change will be judged against that image. Seen in:
   `Read baselines/pages.spec.ts/dashboard-desktop-light.png` (Green banner, HRV "Fired", Readiness "Fired"). Smallest
   fix: in `buildHistory` use the product rule, `red = hrv fired || (sleep fired && readiness fired)`. For the normal
   today, set signals that clear (for example override `hrv` and `readiness` to clear on `defaultRange.to`) rather
   than forcing only `condition`. Add a vitest that checks each served `ThrottleDayDto`'s condition against that rule
   in every scenario. Then run `make visual-accept` for the dashboard baselines.

### Done-when
- A generator for every endpoint, with keys checked against wireContract.json — met. There are 13 routes, one per
  `getJson` path in client.ts, enforced by "has a generator for every endpoint". Experiment (a) turned the key check
  red. The implementer's undo of a wireContract key also turned it red.
- Every matrix shot has a committed baseline; `make visual` passes twice; `git status` clean after — met. Matrix:
  7x4 + 7 families x2 + 6 scenario shots x4 + 2 dialog = 68 files, and 68 are committed. My two runs in the worktree:
  `68 passed, 16 skipped`, 25.4 s and 25.1 s, exit 0 both times. `git status --short` was empty after them.
  Experiment (b) showed a missing baseline fails the run.
- No unmapped request — met. Both runs were green, and experiment (b) showed an unmapped wellness query fails the shot.
- Red-day and normal dashboard baselines are not byte-equal — met. The "committed baselines" vitest compares the four
  projects. With finding 1 fixed it must still hold, because today becomes Green with its signals clear.
- Report: shot count, size, runtime — pending by design (written after the gate). My measurements: 68 PNGs, 12,904 KB
  (`du -ck`), about 25 s.
- Known defects named in the report — pending by design. Seen: strength mobile is 568 px wide (overflow). Mobile nav
  tabs are cut off at the right edge ("W..." in `api-error-runs-mobile-light.png`). After finding 1 is fixed, the
  throttle inconsistency is a fixture bug, not a product defect, so it must not be listed as one.
- `make check` then `make check-task` — make check was claimed GREEN and I did not re-run it. check-task is not run
  yet (it comes after the stamp).

### Observations
- A shot over 4,000 px is clipped to the viewport width (`clip.width = viewportSize().width`), while shorter
  full-page shots keep the overflow width (strength mobile 568 px). A tall page that overflows horizontally would
  hide its overflow. This is informational because no current baseline is both tall and wide.
- `run.sh` writes `dist` and results to `/tmp/autonomics/<checkout>/visual` for every worktree of the checkout, so
  two worktrees running `make visual` at the same time overwrite each other's `dist`.
- The fixture directive strings ("All clear: train as planned.") are not the production directives from
  ANALYTICS.md. This is harmless for a visual test, but it is one more way the baseline differs from production.

### Not reviewed
I did not open every one of the 68 PNGs; I looked at 4 of them. I did not read the generators in body.ts, runs.ts,
summary.ts or strength.ts line by line. I did not re-run `make check`.

## Round 2 — c09b527f (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In `falsify-M3.7` at c09b527f I first put back the round-1 defect: in `buildHistory`, `red` was again
"two or more of the four signals fired". I expected the new rule test to go red: `npx vitest run visual` failed 1 of
18, "serves only throttle days whose condition follows the product rule". Next I disabled the calm frozen day
(`calm = date === "never"`). I expected "differ" to fail because the normal today would be Red again: it failed 1 of
18. Both mutations were reverted. Then `make visual` ran twice from a clean tree: 68 passed, 16 skipped, exit 0 both
times, and `git status --short` was empty afterwards.

### Findings
none

### Done-when
- Round-1 finding 1 — fixed. `dashboard-desktop-light.png` now shows Condition Green with all four signals Clear and
  the directive "Z4/Z5 work cleared, 100% strength volume.". Every red Condition cell in the heatmap now matches HRV
  fired, or sleep and readiness both fired. 18 PNGs changed in c09b527f, all from the throttle fixture: dashboards and
  the garmin dialog. 68 baselines are still committed.
- Generator per endpoint, baseline per shot, two passing runs with a clean tree, no unmapped request, red-day vs
  normal not byte-equal — still met. The vitest suite is 18 of 18, and the "committed baselines" test still passes.
- Report (shot count, size, runtime, known defects) and `make check-task` — pending by design, after the stamp.

### Observations
- The new rule test compares each day with `isRed` from `fixtures/throttle.ts`, the same function that built the
  day. A wrong `isRed` would make the fixture and the test wrong together. It does catch the round-1 regression, and
  the rule is short and cites ANALYTICS.md. Writing the rule inline in the test would make it independent.

### Not reviewed
I did not re-open the other 17 changed PNGs (I checked the desktop-light dashboard only). I did not re-run
`make check`.
