# M4.51 — falsifier

## Round 1 — f1af72cb (first pass)
**CODE:** GO
**Class:** —
**TASK:** GO
**Experiment:** I removed each key line of the fix in my worktree and ran the brief's test; every went red, and the four
falsifier experiments went red in the right way, so the tests pin the change. I checked scope, the empty-data
guard, the other callers and one baseline.

### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted `zIndex={markerZIndex}` from the marker ReferenceLine, ran test 1(a) | fix: TimeSeriesChart.tsx:339 | caught: 1(a) red, compareDocumentPosition = 0 (marker over bar) |
| E2 | Replaced clipMarkers call with `[...markers.days]`, ran charts+wellness | Done-when clipMarkers | caught: 9 red, 1(b), 1(c) and all seven family cases |
| E3 | Dropped `markers` from Vo2Section's chart, ran the vo2 case | Done-when WellnessView Vo2Section | caught: vo2 red, no "VO2 max markers" list |
| E4 | Removed `dayTags` prop from WellnessPage, ran test 3 | Done-when WellnessPage | caught: test 3 red, no "VO2 max markers" list |
| E5 | grep markers in src/body and src/summary; tsc --noEmit | gate: Contracts other callers | caught: no markers in body/summary; tsc clean; 3 callers only |
| E6 | Opened wellness-desktop-light.png baseline | gate: visual baselines | caught: dashed lines and a "Tagged day" key under both charts; 16 PNGs match the claim |
| E7 | Traced clipMarkers reduce against empty data | bug class: reduce on empty array | equivalent: empty guard short-circuits; hasValue of [] is false so the reduce is never reached |

### Findings
none

### Outside the change
none

### Done-when
- types.ts two interfaces — met: diff appends ChartMarker and ChartMarkers; tsc clean.
- TimeSeriesChart.tsx edits — met: diff matches the brief; E1 and E2 pin markers and clipping.
- WellnessView.tsx dayTags, markers, pass-throughs — met: diff matches; E3 proves the vo2 pass-through.
- WellnessPage.tsx query and prop — met: diff matches; E4 proves the wiring; query sits after settings.
- Red-first vitest tests — met: present; each goes red under its mutation (E1-E4).
- Falsifier experiments (1)-(4) — met: all four re-run here, all red (E1-E4).
- make visual green and 16 baselines — met: 16 PNGs match claim and diff; desktop-light shows markers.
- empty-wellness and interactions PNGs unchanged — met: diff moved only the 16 pages.spec.ts PNGs.
- make check green — met per claim; tsc clean here (E5); make check-task is step 7, pending.

### Observations
- LoadFocusBars (load family, outside the family-chart grid) gets no markers; the Done-when and decision (1)
  enumerate exactly the family charts and the VO2 max chart, so the exclusion is per the brief.
- Markers clip to the chart data, not the onlyWithData rows; a tagged gap day still draws its line, which
  matches the tagged days of the range.

### Not reviewed
- make visual and make check-task not re-run (expensive gates; implementer runs them after the stamp).
- Baselines judged by list match plus one spot-check, not all 16 opened.
