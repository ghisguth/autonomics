# M1.39 — falsifier

## Round 1 — 813da826 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I did four mutations in `worktrees/falsify-M1.39` and ran the wellness, format and StatusChip suites
after each: (1) chip branch in `WellnessView.tsx` disabled (`if (false)`); (2) `UNBALANCED` toned `good`;
(3) sentence case removed from `hrvStatusLabel`; (4) the `value === null` guard removed. I expected each to go red.
(1) 1 failed (the toned-chips test), (2) 1 failed (UNBALANCED row), (3) 5 failed (4 label rows + the view test);
(4) all 89 passed in vitest, but `tsc` rejects it (TS2345, `null` not assignable to `tone`/`format`), so `make check`
catches it. I also ran the three new test files against BASE 7d901c1b: 21 failed, as claimed.
### Findings
none blocking
### Done-when
- Red vitest first, failing at BASE — met: new tests on BASE source, 21 failed (StatusChip import missing, labels
  tone/label rows, the WellnessView chip test); at HEAD `npx vitest run` gives 51 files, 517 tests passed.
- Each HRV status to tone and sentence-case label, unknown neutral with raw text — met: `labels.test.ts` rows for
  BALANCED/UNBALANCED/LOW/POOR/SOMETHING_NEW; mutations (2) and (3) turn them red.
- A training status code and a fitness trend code each render their tone — met: the WellnessView test checks
  `Tapering` as `text-muted` and `Improving` as `text-good` chips; all codes 0-10 and 1-4 are in `labels.test.ts`.
  Mapping matches the brief (Maintaining training status = good, Maintaining trend = neutral).
- No `#` hex in changed `.ts`/`.tsx` — met: grep of added lines in the diff finds none; colours use
  `--good/--caution/--bad` and the new `--caution-subtle` (light and dark, plus `@theme`).
- `make check`, `make check-task`, report, `make end-task` — not mine to run; the implementer's later steps.
### Deviation judged
`DailyTableColumn` has no `tone`; the tone lives on `WellnessColumn` and `WellnessView.tsx` renders the chip through
the existing `render`. Accepted: `DailyTable` already delegates all cell content to `render`, so the result is the
same with no change to the shared component (BodyView uses it too). `WellnessView.tsx` is not on the Touch list, but
it had to change anyway: at BASE it returned string values raw and never called `format`, so the sentence-case label
could not show without editing it. Nothing in the Do-not-touch list (DTOs, `wireContract.json`, other families'
columns, Makefile, AGENTS.md) is in the diff.
### Observations
- No vitest covers a null value in a toned column (mutation 4 survives the tests); only the type checker guards it.
  A `hrvStatus: null` row asserting the dash would close it.
- `hrvStatusLabel` uses `status in hrvStatusTones`, and the tone lookup uses a plain object: prototype keys
  (`"constructor"`, `"toString"`) count as known. Garmin will not send them; `Object.hasOwn` would be exact.
- The neutral chip uses `bg-surface-muted`, the same as the zebra row background, so on even rows (over ten rows) a
  neutral chip loses its pill outline. The text still reads.
### Not reviewed
`make check` not re-run (the claim states GREEN; the type check was exercised by mutation 4 only).
