# M6.113 — falsifier

## Round 1 — c0d22578 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I restored the literal, dropped the invalidation line, mutated bodyGoals(); each went red as planned.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Literal back at integrity.ts:26; ran the test file | done-when 4 | caught: scan red naming ./integrity.ts |
| E2 | Dropped the bodyGoals() line, ran test | fix: integrity.ts:26 | caught: behaviour red at :27, scan green |
| E3 | bodyGoals() -> ["body", "goals"] | bug class: queries.ts:43 prefix trap | caught: behaviour red, scan green |
| E4 | Planted the literal in api/client.ts | fix: integrity.test.ts:9-18 | caught: scan red naming ../api/client.ts |
| E5 | Quoted the prefix in a test file | fix: integrity.test.ts:14 | equivalent: tests excluded by design, green |
### Findings
none
### Outside the change
none
### Done-when
- bodyGoals exported next to bodyGoal; integrity.ts uses it — met: diff, queries.ts:43 and integrity.ts:26
- Red-first scan guard, red at Base on integrity.ts:26 — met: E1, scan red naming ./integrity.ts
- Behaviour guard marked passes-at-base — met: marker at integrity.test.ts:22; E2/E3 make it red
- Falsifier experiment: literal back, scan red — met: E1 this round
- vitest src/settings and make check green — met: 103 tests passed; check: GREEN
- make visual no shot changes — met: 86 passed (32.1s), no PNG in diff, lane clean after
- report states runtime and "none" — pending: report follows check-task
- make check-task green — pending: runs after GO
### Observations
none
### Not reviewed
none
