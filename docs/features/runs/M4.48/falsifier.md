# M4.48 — falsifier

## Round 1 — 0990f54e (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I rounded PRaw to 4 decimals in MapTest and hard-coded IsBest false, expecting the
mapper test red each time; both went red on exactly the pinned assertion. Dropping `Acwr = e.Acwr`
from the RollupStore projection turned the component test red. At BASE with the new test classes
copied in the route answered 404 and the controller test failed CS0103. Every Done-when class
re-run clean at HEAD is green.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | `PRaw` → `Round(fit.PRaw, 4)` in MapTest | Done-when 2 (unrounded p) | caught: golden H1 test red on `test.PRaw` |
| E2 | `IsBest = row.IsBest` → `false` in MapLag | Done-when 2 (IsBest passes through) | caught: scan test red on `AerobicHighLagScan[0].IsBest` |
| E3 | dropped `Acwr = e.Acwr` from the wellness projection | Done-when 3 (h6a/h6b fit on Acwr) | caught: 20-week component test red, 503 test passed |
| E4 | checkout BASE 84a3b74, copied both test classes in, ran them | Done-when 1 (red first) | caught: 404 where 503/200 expected; CS0103 on the controller test |
| E5 | parsed `Baselines/Api/api-hypotheses.json` | Done-when 4 (golden baseline shape) | caught: 11 weeks, familySize 0, 14 keys in order, 10 scan rows, key order matches the brief |
| E6 | re-ran every Done-when test class clean at HEAD | Done-when 2-6 | caught: 4/4, 2/2, 20/20, 107/107, 20/20, 3/3, npm 1135/1135, all green |
### Findings
none
### Outside the change
none
### Done-when
- Red first — met: E4 at BASE 84a3b74 — route 404 red, CS0103 on the controller test.
- Mapper test green pinning golden values, midpoints, InsufficientData and IsBest — met: 4/4;
  E1/E2 show the unrounded-p and IsBest pins fail on mutation.
- Component test green (503, 20 seeded weeks, keys, h6a/h6b) — met: 2/2; E3 shows the Acwr hook
  is pinned.
- Golden snapshot with accepted baseline — met: 20/20; baseline shape pinned by E5.
- Inventory and outage entries — met: 107/107 and 20/20 with the inventory row and outage
  InlineData for `api/hypotheses`.
- Wire contract, types.ts, npm test — met: WireContractTests 3/3, npm test 1135/1135;
  BaseWireType branches sit before the `[T] extends [string]` branch.
- Falsifier experiments (c) and (d) — met: E1 and E2 above; (a) re-verified as E3, (b) is the
  implementer's ToEven mutation on the same midpoint assertions.
- SPA: no shot changes — met: no PNGs in `git diff 84a3b74 --stat`; only wire types.
- `make check` then `make check-task` green — `make check` claimed GREEN (not re-run, per skill);
  `make check-task` runs after this GO by process.
### Observations
none
### Not reviewed
`make check` re-run (skill forbids redoing what it checks); the implementer's own E2/E4 mutations
(ToEven, deleted controller) — their targets are covered by E1/E2 here.
