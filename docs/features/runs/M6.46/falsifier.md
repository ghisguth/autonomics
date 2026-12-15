# M6.46 — falsifier

## Round 1 — a8c6ba5e (first pass)
**CODE:** GO
**Class:** ->
**TASK:** GO
**Experiment:** I deleted the single fields.ts line (the only production hunk) and ran the settings suite;
I expected exactly the four new/changed tests to go red; 4 failed, 87 passed, with
"Unable to find a label with the text of: Baseline gap (days)" three times plus the spinbutton-count failure,
the same red output the claim reports at BASE.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted the whole `baselineGapDays` entry from `fields.ts`, ran `npx vitest run src/settings/` | fix: fields.ts:31 (Done-when 3c) | caught: 4 failed, 87 passed — cases 1-3 fail on the missing label, case 4 (count) fails |
| E2 | Removed `help:` from the entry, ran the settings suite | Done-when 3a | caught: case 1 red on the description assertion, case 3 red too; 2 failed, 89 passed |
| E3 | Changed the entry's `kind` to `"decimal"`, ran `SettingsFormView.test.tsx` | Done-when 3b | caught: case 1 red on `step`, expected `"1"`, got `"any"` |
| E4 | Changed case 3's 400 mock key to `$.throttle.baselineGapDays`, ran `SettingsPage.test.tsx` | bug class: splitProblem key mapping (form.ts:79) | caught: 49 passed — the `$.` form maps to the field as well |
| E5 | Opened each of the four changed baseline PNGs against `git show 8d8a4a04:<path>` | gate: visual pages.spec settings-* | caught: all four differ only by the new field and help line in General; no other shift, no real identifiers |
### Findings
none
### Outside the change
none
### Done-when
- Entry in `fields.ts`, one line, exact text, after `baselineDays`; order `minimumSignals`, `baselineDays`,
  `baselineGapDays`, `minimumBaselineDays`; no other file under `src/` — met:
  `git grep -n baselineGapDays -- src/Autonomics/ClientApp/src/settings/fields.ts` prints line 31;
  `sed -n '29,32p'` shows the order; `git diff 8d8a4a04 --stat` touches only fields.ts (+1), the two test
  files and the four baseline PNGs.
- Red first, four cases — met: E1 reproduces the claimed red output (4 failed, 87 passed, same messages) by
  removing the only production hunk; placement matches the brief (case 1 last in SettingsFormView.test, case 2
  replaces the old carry-over case including its `passes-at-base:` comment, case 3 after the `$.` case,
  case 4 count 13 to 14).
- Falsifier experiments (a)(b)(c) — met: E2, E3, E1, each red as the brief requires.
- SPA brief: visual green, greps, four PNGs changed with reasons — met: the settings grep finds only
  `pages.spec.ts:23`; the find lists exactly the four PNGs; all four change and match the stated reason
  (E5); the green run after `make visual-accept` is the claim's output, accept commit a8c6ba5 exists.
- `make check` then `make check-task` green — met on the claim for `make check` (GREEN, tree clean at HEAD);
  `make check-task` runs after this round by design and is not runnable here.
### Observations
- The claim and brief say the field "fills the fourth column of the General row"; in the desktop shots the new
  field sits in the third column and the fourth is filled by Minimum baseline days — the row fills four
  columns. Wording only.
- The mobile baselines are capped at 4000 px, so the new shots cut the bottom System status lines; consistent
  with "the page gets taller" (content shifts down).
### Not reviewed
- The `make visual` green run inside the pinned Playwright container (claim's output; I verified the baselines
  moved correctly instead).
- The C# side: the diff changes no C#, nothing to review.
