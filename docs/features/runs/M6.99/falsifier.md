# M6.99 — falsifier

## Round 1 — c8cf1e96 (first pass)
**CODE:** n/a (T1)
**Class:** —
**TASK:** GO
**Experiment:** I restored the DOM-position `even:` stripe in my worktree and ran the new parity test; I expected
red, and got "H2: expected false to be true"; the same failure reproduces at BASE with only the test copied in.
Every branch the diff adds was then mutated in turn — the five H4 checks keyed to H5, the parity ternary flipped
and unguarded, the guard filter's exclusion removed, the widened glob probed with a planted .ts offender — and
each went red in exactly the tests that cover it, except the `.test.ts` exclusion, which cannot bite today.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Restored `${zebra ? "even:bg-surface-muted" : ""}` at HypothesesView.tsx:74; ran the parity test | Done-when 1; fix: HypothesesView.tsx:74 | caught: red — "H2: expected false to be true", the brief's falsifier experiment |
| E2 | Flipped the parity at HypothesesView.tsx:74 to `index % 2 === 0`; ran the parity test | fix: HypothesesView.tsx:74 | caught: red — "H1: expected true to be false" |
| E3 | Dropped the `zebra &&` guard from HypothesesView.tsx:74; ran the view suite | bug class: the stripe when the table is at or below the zebra threshold | caught: red — "zebra-stripes only a table of more than ten tests", expected true to be false |
| E4 | Keyed the table-scan condition at HypothesesView.tsx:38 to "H5"; ran the view suite | fix: HypothesesView.tsx:38 | caught: red — "opens the scan as a row right after the H4 row", expected '' to be 'h4-lag-scan' |
| E5 | Keyed the card-scan condition at HypothesesView.tsx:55 to "H5"; ran the view suite | fix: HypothesesView.tsx:55 | caught: red — "opens the scan as a card right after the H4 card" |
| E6 | Keyed the row toggle at HypothesesView.tsx:78 to "H5"; ran the view suite | fix: HypothesesView.tsx:78 | caught: red — 3 tests: collapsed-scan, scan-row and toggle-style find no button on the H4 row |
| E7 | Keyed the card toggle at HypothesesView.tsx:108 to "H5"; ran the view suite | fix: HypothesesView.tsx:108 | caught: red — "opens the scan as a card" finds no Hide button on the H4 card |
| E8 | Changed lagText's check at labels.ts:39 to `key === "H5"`; ran the labels tests | fix: labels.ts:39 | caught: red — "reads the lag…", '4 wk later' vs 'best 4 of 1-10 wks' |
| E9 | Removed the `.test.ts` exclusion from textBrand.test.ts:13; ran the guard | fix: textBrand.test.ts:13 | equivalent: vite's glob does not return the declaring file itself (with the exclusion gone, only a planted probe was listed although this file contains the string) and no other .test.ts under src/ holds it; the reviewed code keeps the exclusion |
| E10 | Planted src/falsify-probe.ts containing "text-brand"; ran the guard, then reverted the glob to tsx-only | gate: textBrand widened .ts scan (Done-when 3) | caught: widened glob lists './falsify-probe.ts' (red); tsx-only misses it (green) — the widening is what closes the gap |
| E11 | Checked out BASE 5d35ae6a with only the parity test copied in; ran it | Done-when 1 (red at Base) | caught: red — "H2: expected false to be true", matching the claim |
### Findings
none
### Outside the change
none
### Done-when
- Stripe follows the test index and the scan row does not count; red-first test — met: E1 (revert red at HEAD),
  E11 (red at BASE, same message as the claim), E2 and E3 red on flipped and unguarded parity; the test asserts
  every row by index parity with the scan open.
- `lagScanTests` replaced by a plain H4 constant, labels.test.ts follows — met: grep for lagScanTests under
  ClientApp/src returns nothing; E4-E8 catch each site when keyed to H5.
- textBrand scans .ts with test files excluded, StatusBar exclusion kept, guard marked — met: E10 planted .ts
  offender caught by the widened glob and missed by the tsx-only glob; the exclusion stays in the code (E9).
- Falsifier experiment: restore the DOM-position stripe, the parity test goes red — met: E1.
- vitest green and make check green — met: `npx vitest run src/hypotheses/ src/textBrand.test.ts` gave 22 passed
  (4 files); `make check` re-run in the lane: "check: GREEN", exit 0.
- make visual: stripes change only where a shot opens the scan; list changed PNGs or none — met: no fixture under
  visual/ opens the scan (grep for h4Open, h4-lag-scan, "H4 lag" → none) and no baseline PNG changed since BASE,
  so the enumeration is "none" as claimed; the implementer's run reported 86 passed.
- make check then make check-task green — pending: check-task runs on main after make land, not in the lane.
### Observations
The brief's decision line words the constant as `test.key === "H4"`; the code exports a named `LAG_SCAN_KEY` and
compares against it — a named plain constant, matching the goal of ending the false generality and avoiding a
magic string at five sites. Judged consistent with the brief and its registry note.
### Not reviewed
The container suite behind `make visual` was not re-run (not cheap); its premise is verified instead — no fixture
opens the scan and no baseline changed. `make check-task` runs on main after the lane lands.
