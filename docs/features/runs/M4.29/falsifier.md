# M4.29 — falsifier

## Round 1 — b32c2456 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In worktree falsify-M4.29 I applied 11 one-line mutations and ran `npx vitest run src/settings`
(baseline 83 passed). Red as expected: h2 moved out of the legend (SettingsCard test), visible "(rule n)" instead of
the sr-only span (12 red), prompt reprocess sent with a range (1 red), `setRulesChanged(true)` always (1 red).
Survived (83 passed): Discard without `setRulesDraft(null)`; Discard without `setErrors({})` and
`setFormError(null)`; `reprocess.clear()` removed from `SettingsPage.submit`; `id={fieldsId}` removed from the rule
grid (aria-controls points nowhere); bar condition without `save.isPending`; `key={discards}` removed; hook `retry`
clearing the failure first.

### Findings
1. Discard is proven only for the throttle draft. The Done-when says "Discard clears the draft, the rules draft, the
   errors and the form error"; dropping the rules-draft reset or the errors/form-error reset leaves every test green.
   A rules-only change then survives Discard and the bar stays; a stale "Save failed" returns in the bar on the next
   edit. — mutate `discard()` in `SettingsPage.tsx`, run `npx vitest run src/settings` — smallest fix: one
   SettingsPage test that edits a rule, gets a 400 with a field error and an unknown-key error, clicks Discard, and
   asserts the rule value is back, the Save region is gone, and after a new change the region holds no alert and
   the field has no error.
2. The reprocess outcome reset on a new save is unproven: without `reprocess.clear()` in `submit`, a second rules save
   shows the old "Reprocessed N activities" next to the fresh prompt. — remove the line, tests stay green — smallest
   fix: extend "offers a full reprocess after a rules save" with a second rules edit and save, and assert that no
   "Reprocessed" status shows.

### Done-when
- (1) SettingsCard, fieldset/section, h2 in legend, float-left w-full, clear-left — met (code read; mutation I red).
  Throttle, Targets, Run classification fieldsets; HR zones, Apply to activities sections. System status untouched
  (shell out of scope): accepted reading.
- items-end grids; "Bad HRV status days" plus help line; help and error ids both in aria-describedby — met
  (SettingsFormView test 74).
- (2) Rules collapse: summary, Edit with aria-expanded/aria-controls, added open, errored forced open (client and
  server), open state follows move and remove — met (RunRulesEditorView tests, SettingsPage 662/679).
  aria-controls target is not asserted (mutation F survives): observation.
- ruleSummary in rules.ts: fixture, empty, half-typed — met (rules.test.ts 37-53).
- sr-only "(rule n)" — met (mutation J: 12 red).
- (3) SaveBar: region "Unsaved changes", last child after ServiceInfo, sticky bottom-0 z-30, Discard, Save with
  `form="settings-form"`, error in the bar, intro text — met in code; Discard clearing rules draft and errors
  unproven (finding 1).
- Outcome line, rules-changed prompt, full reprocess, shared `useReprocessActivities` in all three users — met; no
  third copy of the mutation in the diff.
- HR zones keep their automatic range reprocess and inline Retry, no second prompt — met (reading accepted).
- (4) HR table bare numbers, bpm header line, nowrap on date and number cells — met (HrZonesSectionView test 38;
  baseline shows it).
- Vitest tests named by the brief — present; `npx vitest run src/settings`: 8 files, 83 passed.
- Baselines: `git diff ca9c7ee8 --stat` lists only the four settings-* PNGs, in their own commit b32c245. I opened
  settings-desktop-light and settings-mobile-dark: in-card headers, help line under "Bad HRV status days" with the
  HRV row bottom-aligned, one collapsed rule row, no mid-page Save, HR table bare numbers under bpm headers, System
  status last. No unexplained shift.
- Phone check and `make check-task`: implementer's, not re-run here.

### Observations
- `ruleSummary` uses `formatDecimal(m / 1000)` plus " km" rather than `formatKm`, so a range carries the unit once
  (`10.0–21.1 km`); reasonable, but the brief named `formatKm`.
- `aria-controls` names `rule-<i>-fields`, which is absent while collapsed; allowed by ARIA, untested.
- The `save.isPending` half of the bar condition is near-dead: a pristine form has no submit button, so a browser does
  not submit implicitly; harmless.
- On the desktop baseline the help line lifts the whole HRV row's labels, leaving a gap under "HRV"; this is what
  items-end does by design, per the brief.

### Not reviewed
Dark desktop and light mobile PNGs (same commit, same changes expected); the /tmp phone screenshots.

## Round 2 — 52040882 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** At 52040882 in falsify-M4.29 (85 passed unmutated) I re-applied the round-1 survivors one at a
time: Discard without `setRulesDraft(null)`, without `setErrors({})`, without `setFormError(null)`, and `submit`
without `reprocess.clear()`; I expected each to turn a new test red; each did (84 passed, 1 failed): the first three
fail "Discard restores the rules and clears the field errors and the form error", the last fails "clears the earlier
reprocess result when the rules are saved again".

### Findings
none. Round 1 findings 1 and 2 are fixed by tests only; `git diff b32c2457..52040882 --stat` touches only
`SettingsPage.test.tsx` (35 lines added), so no production code changed since round 1.

### Done-when
- Discard clears the draft, the rules draft, the errors and the form error — met: the new test checks the restored
  rule heading, the region gone, and no alert or field error after a new change. Each reset has its own red mutation.
- All other items as in round 1; `npx vitest run src/settings`: 8 files, 85 passed.

### Observations
- The round 1 heading names `b32c2456`; the reviewed commit was `b32c2457` (typo; the earlier round is left as
  written).
- Round 1 observations still stand (aria-controls target untested, `formatKm` not used).

### Not reviewed
As in round 1: the dark desktop and light mobile PNGs, the /tmp phone screenshots.
