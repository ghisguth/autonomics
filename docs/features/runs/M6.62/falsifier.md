# M6.62 — falsifier

## Round 1 — 9ec661d2 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** BASE's `DiTokenClient.cs` in the HEAD worktree (outageStep forgotten); the mixed test went red.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | BASE + HEAD tests; ran DiTokenClientTests | Done-when 2 | caught: mixed red, expected 503 got 400; 19/20 |
| E2 | same tree; ran GarminAuthClientTests | Done-when 2, 3 | caught: json-400 row red; 404 guard green at BASE |
| E3 | BASE DiTokenClient.cs at HEAD | Done-when 7 | caught: mixed red 1/20 (a partial mutation died on IDE0059) |
| E4 | grep for the replaced 503 HTML string | Done-when 4 | caught: none left outside TestHtml.cs |
| E5 | read verdict logic and probe goldens | Done-when 5 | caught: verdict only from step outcome; goldens 200-only |
| E6 | re-ran the five test commands + make check | Done-when 6 | caught: all green; make check GREEN, INFO 2 |
| E7 | probe cf-403+503+400, swap branch order | bug class: DiTokenClient.cs | caught: green at HEAD, red swapped |
### Findings
none
### Outside the change
none
### Done-when
- outageStep remembered and reported — met: E1-E3 red without the fix, green at HEAD (E6).
- red-first tests — met: E1, E2 with the exact claimed failures. The lone-400 'Blocked' label
  conflicts with '(M4.34's behaviour unchanged)'; the parenthetical binds: BASE tests pin Rejected
  and Scope keeps them green, so lone-400 behaviour is correctly unchanged.
- 404 row and honest stub — met: 404 test green at BASE (E2); ContentOf sends no header when the
  row claims null; the (408, "", null) row and the stub now agree.
- one constant — met: 3 + 8 replacements are the eleven copies; grep shows none left (E4).
- EvidenceBlock and report — met: no outcome rename, so the untouched file is right (E5).
- test commands and make check — met: E6. The brief's project path holds no GarminConnectClientTests;
  the real suite is green at src/Autonomics.Garmin.Tests.
- falsifier experiment — met: E3 under /private/tmp.
- make check-task — the implementer's gate after GO; the falsifier never runs it.
### Observations
- Brief paths are off: GarminConnectClientTests lives in src/Autonomics.Garmin.Tests/Connect/;
  EvidenceBlock under tools/; a '*GarminProbe*' filter matches no class (the claim ran the project).
- DiTokenClient's `refusal` restates GarminAuthClient.IsRefusal's shape instead of reusing it; minor.
- No existing test pins cf-block + outage + json-400-last (E7's probe filled it); the code is right.
- E7 detail: probe green at HEAD, red with branches swapped (503 overwrote the cf-403 step); the two
  Connect 503 copies are the different `<html>Service Unavailable</html>` string, as the claim says.
- The 408 row is transient either way, so 'no Content-Type when null' is pinned by code, not a test.
- StubHandler.cs is outside Touch, but Done-when item 3 sanctions it and the claim reports it.
### Not reviewed
make check-task and the full suites behind it; EndToEndTests (needs a deployed app).
