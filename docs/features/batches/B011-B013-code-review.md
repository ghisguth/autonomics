# Code review of B011, B012 and B013 (2026-12-15)

Architect review before the open-source work. Six read-only reviewers each took one area (B013 sync A, B013 sync B,
B013 analytics and API, B013 SPA, B011 first half, B011 second half with B012) and read, task by task, the brief with
its amendments, the report, the last falsifier round and the full diff of every code commit. The architect checked
the serious findings against the code at HEAD before filing; all of them held. Nothing was built or run for the
review.

## Verified bugs (the ones that change behaviour)
- Backfill job (M5.27): shutdown does not wait for a chunk that starts after a sync ran during a pause; a stop during
  the pause throws instead of ending the job (M6.67).
- Backfill 409 during chunk 2 or later names the previous chunk's finished run (M5.29 -> M6.68).
- Backfill (M5.24): a partial chunk moves the frontier, so a one-off 5xx loses that day for good (M6.69).
- Sleep probe (M4.50): any failed probe makes the run partial; real Garmin's answer to a future date is unknown (M6.71).
- Garmin login (M4.34): outage pages then a JSON 400 report Blocked and start the lockout (M6.62).
- Refresh stop during a run is missing from failed_steps (M2.26 -> M6.63).
- Activity detail (M4.2): strength sessions show sets, reps and tonnage as null (M6.53).
- Day tags PUT (M4.1): an undefined numeric tag answers 500 (M6.72).
- Activity drawer (M4.47): Back after close does nothing visible; entry buttons are text-sized (M6.51).
- Tag-save error (M4.52) still shows under another day when the save fails after the switch (M6.54).
- Goal card (M4.44) is stale for 30 s after a target change (M6.56).
- db-sync (M4.13) deletes the whole HR zone profile archive when run against an empty table (M6.76).
- Settings and zone saves after a reprocess-integrity 500 keep stale state and can report a reprocess that never ran
  (M6.13 -> M6.78).
- Weekly digest (M4.38) treats a full week with no data as a week of zero load (M6.79); the review strip (M6.23)
  averages sleep over days without sleep data (M6.80).
- Every DbException answers 503 and is not logged, schema errors included (M6.24 -> M6.81).
- No error boundary: a failed lazy chunk blanks the app (M6.22 -> M6.82).
- Dark mode: neutral chips vanish on striped rows (M6.58). MockGarmin red days score only 10 or 18 (M6.84).

## Fix rows filed into B013
| Row | Tier | Fixes | Title |
| :-- | :-- | :-- | :-- |
| M6.51 | T2 | M4.47 | Activity drawer: Back after close works, entry buttons meet 44 px with a visible affordance and names that match their labels |
| M6.52 | T1 | M4.47 | Activity drawer formatting: whole bpm, a swim/other branch, an HR-source label, no zone hint for strength; one shared Sheet and dateButton |
| M6.53 | T2 | M4.2 | Activity detail: load strength_sets so the detail's activity equals the list entry; one shared ActivityFacts projection |
| M6.54 | T1 | M4.52 | Throttle strip: a tag-save error shows only under the day it was saved for, also when it fails after a day switch |
| M6.55 | T1 | M4.42 | Tag chips keep keyboard focus while a save runs; no Monday ticks on empty Tags cells; one strip test fetch helper |
| M6.56 | T1 | M4.44 | Goal card: a settings save refreshes it; the weight line has separators and a rate label; 'no floor saved' is not 'No data' |
| M6.57 | T1 | M4.49 | Hypotheses page: H4 toggle as an action link with focus ring and target, the lag scan opens under H4, consistent labels; a test bans text-brand |
| M6.58 | T1 | M4.49 | Dark mode: neutral status chips stay visible on zebra rows |
| M6.59 | T1 | M4.54 | One ZEBRA_ABOVE_ROWS constant in components/, used by all five tables |
| M6.60 | T1 | M6.46 | Settings form: help lines sit under their inputs, so the General row's labels line up |
| M6.61 | T1 | M4.51 | Wellness markers: the tag names are visible to sighted users and the Tagged day key lines up with the series legend |
| M6.62 | T1 | M4.34 | Garmin login: an exchange whose only blocks were outage pages is an Outage; refusal tests pin 400/401/403 JSON |
| M6.63 | T1 | M2.26 | Sync: a refresh stop during a run is listed in failed_steps, as at open; one yyyy-MM-dd helper |
| M6.64 | T1 | M6.48 | Request count: a request re-sent after the forced refresh counts twice, pinned by a test; the open-failure count uses the session's number |
| M6.65 | T1 | M6.27 | Cursor retry: ResumeFrom doc states the retry rule; retried range computed once; the day >= resumedFrom half is tested |
| M6.66 | T1 | M6.26 | Pacing test waits on the request count, not on fixed real-time sleeps; the non-object test name matches its rows |
| M6.67 | T2 | M5.27 | Backfill job: shutdown waits for it and a stop ends it at the pause; the job flag and newest run are set before it starts |
| M6.68 | T1 | M5.29 | Backfill 409 during chunk 2 or later answers that chunk's running run; deterministic backfill tests |
| M6.69 | T2 | M5.24 | Backfill: a chunk whose transient failures hit projected endpoints is fetched again once, not walked past |
| M6.70 | T1 | M5.24 | Backfill and probe docs: GARMIN.md wording, wraps and page cost; Makefile BASE_URL help; migration newline; stray $ strings |
| M6.71 | T1 | M4.50 | Sleep probe: a failed probe counts toward the outage stop but does not make the run partial |
| M6.72 | T1 | M4.1 | Day tags PUT: an undefined numeric tag answers 400, not 500 |
| M6.73 | T1 | M4.4 | Goal tracker: tests for below-and-rising ETA and a min-only band; ETA from the unrounded distance; API.md wording |
| M6.74 | T0 | M4.48 | Docs: /api/hypotheses in the API.md route table; H4 best-lag caveat; M6.28 'Green from day 47' wording |
| M6.75 | T1 | M4.3 | Analytics cleanups: HypothesisEngine lag scan extracted, private SqrtPi, one hypotheses fit mapping, throttle test settings helper, validator null branch |
| M6.76 | T2 | M4.13 | db-sync never deletes the HR zone profile archive from an empty table; help, usage and summary say what it removes |
| M6.77 | T1 | M4.41 | Settings errors and helpers: no '.:' in reprocess-integrity messages; one invalidateActivityQueries; tests check every activity resource and the reprocess directly |
| M6.78 | T1 | M6.13 | Settings and zone saves after a reprocess-integrity 500: refresh the stored state and point to Apply; ANALYTICS.md section 4; dead code |
| M6.79 | T1 | M4.38 | Weekly digest: empty weeks are skipped by one shared rule; one punctuation convention; export tests use real digest text |
| M6.80 | T2 | M6.23 | Weekly review strip: nightly sleep and the baselines come from /api/weekly, not the browser |
| M6.81 | T1 | M6.24 | Database handler: only transient database errors answer 503, and each is logged; API.md notes Development |
| M6.82 | T1 | M6.22 | SPA: an error boundary with Reload for lazy route chunks; the plain 'Jan' month tick is tested |
| M6.83 | T1 | M6.12 | Throttle strip cells: a visible selected state and one tab stop with arrow keys |
| M6.84 | T1 | M5.25 | MockGarmin: red readiness scores spread over 10-25; template parity helper and named constants; GARMIN.md VarySamples row |
| M6.85 | T1 | M3.34 | FitZipBuilder: every message goes through WriteMessage, with a shrinking-session test |
| M6.86 | T1 | M6.41 | Throttle strip tests and text: no dead 'Widen' button, renderWithProviders reused, '1 day' not '1 days' |
| M6.87 | T1 | M6.40 | Visual testing: the 0.05 threshold is documented; SHOT_THRESHOLD comment is right and not exported |
| M6.88 | T1 | M3.38 | Test hygiene: no investigation history in comments, named waits; M6.39 test name |

Each row's notes carry the file:line evidence and the fix.

## Not filed as rows
- **Git author e-mail.** Every commit carries the owner's personal address in its author metadata. The repo's
  personal-data check does not read git metadata. Before publishing: rewrite authors to a noreply address or publish
  a fresh history. The owner decides; agents never rewrite history.
- **`// passes-at-base:` markers** in about 37 test files are workflow jargon to an outside reader. A process
  question for `/arg-process` (keep, rename, or move the evidence out of the source).
- **Brief-writing gaps that recurred** (for `/arg-process`): briefs did not carry the repo's own guards (the
  undefined-enum check on JSON enums, the API.md route-table row for a new route), prescribed formulas without a
  check (MockGarmin's red score), designed SPA entry points without the 44 px rule, and changed shared state
  (`CurrentRun`, `_running`) in an amendment without naming its owner.
- **Owner choices, recorded only:** M4.2 rounds strength weights to 1 decimal (FIT has 1/16 kg, so 22.25 kg shows
  22.3); M4.34 answers a login during an outage lockout with the rate-limit message.

## Clean
M6.21, M3.42, M6.42, M6.45, M3.43, M5.26, M3.39, M4.45, M4.53 and M4.37 (one nit) were judged clean. M6.28, M4.43, M4.3
(statistics checked line by line against the POC and CPython's erfc), M4.48, M6.26 and M6.27 are correct in substance;
their rows are tests, docs and cleanups.

