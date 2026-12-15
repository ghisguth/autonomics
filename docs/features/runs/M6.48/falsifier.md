# M6.48 — falsifier

## Round 1 — 50cd401b (first pass)
**CODE:** n/a (T1)
**Class:** ->
**TASK:** GO
**Experiment:** deleted the increment and the finally, then re-counted per logical call; the expected reds all fired.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted `RequestsSent++`; ran both stats tests | Done-when 5a | caught: new test 0 vs 3; non-object red |
| E2 | Deleted the finally assignment; ran DailyFailure | Done-when 5b | caught: stored `"requests":0` vs fake list |
| E3 | Counted once per public method; ran new test | Done-when 5c | caught: red `3 but was 2` — the promised 2 vs 3 |
| E4 | Moved the line before the loop; ran test + class | Done-when 5c | equivalent: green 81/81, no 401 in fixture |
| E5 | Excluded the opening send; ran new test | bug class: undercount paths | caught: red `3 but was 2` |
### Findings
none
### Outside the change
none
### Done-when
- Red at Base, green after — met: BASE + new test gives CS1061 naming `RequestsSent`; HEAD 1/1 (in 81/81).
- Assertions (3, stub count, 2) — met: in the diff; E1 reddens each; HEAD green.
- GarminConnectClientTests green — met: re-run `total: 81, failed: 0, succeeded: 81`.
- SyncComponentTests green, named tests stay — met: re-run `total: 78, failed: 0, succeeded: 78`; E2 proves the pin.
- Experiments (a)(b)(c) — met: (a)(b) red as predicted; (c) red 2 vs 3 (E3); literal move green (E4).
- diff --stat Scope only — met: exactly the six Scope files, 52+/9-.
- SPA none, wireContract grep 0 — met: grep prints 0; no ClientApp file in diff.
- make check green — met: re-ran `check.py quick --base 825ed677` → GREEN; check-task is the implementer's gate.
### Observations
- No test pins the 401 re-send count: E4's mutation survives the class (81/81).
- The clause itself is met by code: the increment sits inside the `while (true)` loop before `SendAsync`.
### Not reviewed
- `make check-task` (forbidden to the falsifier) and `dotnet format` (claim: exit 0; not re-run).
