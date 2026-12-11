# M4.27 — falsifier

## Round 1 — 78587746 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I applied 11 one-line mutants in `worktrees/falsify-M4.27` and ran `npx vitest run src/body`
(39 green at HEAD). Count `rows` instead of `ofKind` (red: three readings on two days), First = latest (2 red),
`formatDecimal` for the change (red: `+0.5 / -1.0`), drop `value:` (red: hidden column), drop the `ofKind.length > 0`
guard (2 red), ratio digits 1 (2 red), Last header dated with `first.date` (red), fat mass valued from `fatFreeKg`
(2 red), the toggle ignored (red: Show charts), drop `unit:` (2 red). One survived: removing the all-dash collapse
in `join` (a pair with no value on either side renders `— / —` instead of `—`); no test covers it. Each mutant
was restored before the next.
### Findings
none blocking.
### Done-when
- (1) Scale charts — met: `bodyFamilies.ts` lists Weight, Fat-free mass, Fat mass (no `compact`), then three compact
  charts; the mass series are `reading()` lines, colours 4 and 5, fat mass valued by `fatMassKg`. No `bar`, `stack` or
  `lastOfDay` is left, and the `BodyView.tsx` branch is gone. Mutant M9 and the series test pin it.
- (2) Tape change table — met: `tapeSites` is the one list behind the charts and the rows. The view counts `ofKind`,
  shows the table for 1-2 readings and the charts for 3 or more, and leaves 0 readings unchanged. The `h-11`
  "Show charts" toggle and the dated First/Last headers work, and `formatSigned` signs the change. Tests and
  mutants M1-M3, M6-M8 and M10 cover it.
- (3) Headers — met: short headers with `unit` and `value` on both tabs; `BodyColumn.unit` is documented (M5, M11).
- Vitest red-first — the reworked tests fail on the mutated paths above; 39 pass at HEAD (re-run by me).
- Baselines — met: the six PNGs sit in their own commit 2dd74f5. I opened body-desktop-light (old and new),
  body-tape-desktop-light and body-tape-mobile-light: two zoomed mass lines replace the 0-80 kg bar, and the headers
  are short with unit lines; the tape desktop table now fits all 13 columns. The report lists all six.
- Phone/desktop check on the local deploy — claimed with screenshots in /tmp; not re-run (deploys are out of scope
  for me).
- `make check-task` — not run (the implementer runs it next).
### Observations
- `join` collapse for a pair with both sides missing is untested (mutant M4 survives); a one-line assert on
  `changeRow("Calf")` in `twoTapes` would pin it.
- The fat mass series is `{ ...reading("fatFreeKg", …, fatMassKg), key: "fatMassKg" }`: it borrows a key and then
  overwrites it, which reads oddly. A `reading()` overload that takes a key without a `BodyKey` source would read
  better.
- `BodyPage.test.tsx` is outside the brief's Touch list. The claim and the report name the one-line change.
- The Scale daily table still scrolls horizontally on desktop (13 columns). The brief's no-clip goal names the
  tape table, which now fits.
### Not reviewed
The local-deploy screenshots and the dark and mobile scale baselines (spot-checked the light pair only).
