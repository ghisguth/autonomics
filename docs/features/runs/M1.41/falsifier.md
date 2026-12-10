# M1.41 — falsifier

## Round 1 — 0d04a04d (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M1.41 I made four mutations to `BodyPage.tsx` and ran `BodyPage.test.tsx`:
(B) `enabled: rangeEmpty` -> `enabled: true`: I expected the no-extra-request test to fail; it did (2 failed).
(C) dropped the `+ 1` in `daySpan`: I expected the Show it from/to assertion to fail; it did (1 failed).
(A) `.at(-1)` -> `.at(0)` (oldest instead of newest) and (D) dropped the kind filter on `last`: I expected a
failure; both survived (6 passed), see Observations. I also restored BodyPage/BodyView to BASE 3af073f with the new
tests: 2 failed (Show it, No readings yet), the third passes as marked.
### Findings
none blocking. The code itself is right for A and D: `WellnessStore.GetBodyAsync` orders by `MeasuredLocal`
ascending, so `.at(-1)` is the newest, and `last` filters by `family.kind`.
### Done-when
- Red vitest at BASE — met: with BASE BodyPage/BodyView, `npx vitest run src/body/BodyPage.test.tsx` 2 failed |
  4 passed; the non-empty test is marked `passes-at-base`.
- Empty range with an older reading shows the date and Show it with the expected from/to — met: test asserts
  `Last reading Tue, Nov 10.` and from=2026-10-12, to=2026-11-10 (30 days ending Nov 10), and the second request
  `from=2016-11-03&to=2026-11-10`; 3660 days inclusive,
  within `DateRange.MaxDays` (difference 3659 < 3660).
- No reading at all shows `No readings yet` with the upload — met (test passes, red at BASE).
- Non-empty range makes no extra request — met: mutation B turns it red.
- `make check` — not re-run by me (claim says GREEN); full `npx vitest run` in the lane: 48 files, 467 passed.
- Scope: diff touches only `body/BodyPage.tsx`, `BodyView.tsx`, `BodyPage.test.tsx`; FitIndexUpload, components,
  types.ts, C# untouched — matches the brief.
### Observations
- Tests do not pin "takes the newest" (mutation A survives: the fixture has one older reading) nor the per-kind
  filter of the last reading (mutation D survives: no test with a tape family and only scale readings before the
  range). Behaviour is correct today; a two-reading fixture would pin both.
- If the second request fails, no notice shows and the page falls back to the old empty charts; acceptable.
- A reading older than ~10 years before the range would show `No readings yet`; the bounded window follows the
  route's limit as the brief asked.
### Not reviewed
`make check` (not re-run); visual layout of the notice in a browser.
