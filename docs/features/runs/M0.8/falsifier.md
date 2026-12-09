# M0.8 — falsifier

## Round 1 — ab4be45 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I ran `check.sample_findings` on a daily sample whose object KEY is a single-word redact-rule
match (an invented surname, given as a redact rule), once with `{"<name>": {"deviceId": 1234567890}}` and once with
`{"<name>": "<name>"}`. I expected every finding to show `<key>` in place of the name. In both cases the name was in
the finding text (`$.<name>.deviceId: id`, `$.<name>: redact`). I also ran 11 single-hunk mutations of check.py and
samples.py in the falsify worktree, with `unittest discover -s tools/tests -p 'test_[cs]*.py'`. Baseline: 3
environment errors (the worktree has no `.venv` for ruff). M4, M6, M7, M9 and M11 turned a test red. These six
SURVIVED: M1 (`sample_segment` without its `text_problem` guard), M2 (`leaks` skipping object keys), M3 (`sweep`
replacing ints under time keys), M5 (dropping the `islink` refusal), M8 (skipping every dotfile, not only `.DS_Store`)
and M10 (`report` printing 0 for every count).

### Findings
1. A finding prints a redact-rule match that sits in an object key. `sample_segment` calls `text_problem(key, [])`
   with no rules, so a plain-word key (`[A-Za-z][A-Za-z0-9_]*`) that matches `resources/redact.json` is put into the
   JSON path of its own finding (when the value is a scalar that breaks a rule) and of every finding under it. This
   breaks the Done-when "no finding message contains the offending value" and the brief's Known trap "never print a
   real value". `make check` prints these lines. The SamplesTest case
   `test_a_key_that_is_a_name_is_not_shown_in_the_path` passes only because `REAL_NAME` contains a space, so
   `SAFE_SEGMENT` rejects it. The redact test uses
   `"Secret Place"`, which also has a space.
   Reproduce: `/tmp/autonomics/Autonomics/exp/exp1.py` (`.venv/bin/python exp1.py <repo>`): the first two lines show
   `leaked_value_in_message=True`.
   Smallest fix: pass `rules` into `sample_segment` (`node_findings` already has them) and add a red test that uses a
   one-word redact key with a nested id finding and a scalar redact finding.
2. Tests: these behaviours have no test that fails without them. Mutating each one leaves the suite green:
   - the stdout counts 20/3/2, a Done-when item. `test_stdout_lists_day_counts_and_synthetic_activity_ids` checks
     only the label "daily payloads".
   - the leak check on object keys (`text_leaks(name, …)` in `leaks`).
   - the time-key exemption for integers in `Scrubber.sweep`. Only the 13-digit epoch exemption is exercised. Untested
     case: a 10-digit epoch in seconds that equals a real id.
   - the `islink` refusal and the `.DS_Store`-only skip in `sample_findings`.
   Smallest fix: assert the three count lines in the stdout test, and add one red case for each of the other four.

### Done-when
- `make samples FROM=../FitnessHealth/data`: exit 0, 20 / 3 / 2, 25 files, byte-identical: met. I ran
  `tools/samples.py --from ../FitnessHealth/data --repo <falsify worktree>`: exit 0, `sample day 2026-11-18`, counts
  20/3/2, `activity 90000000011 running` and `activity 90000000010 strength_training`, 25 files, and `git status`
  clean against the committed samples. A second run with `--from <repo>/data` was also byte-identical (status
  clean). `make -n samples FROM=x DATE=…` passes both flags through.
- Missing FROM, missing DATE, no activity: one `error:` line, exit 2: met.
  `--from /nowhere` gives `error: FROM is not a directory…` with exit 2. `--date 1999-01-01` and `--date 2026-02-30`
  each give one `error: DATE … missing…` line with exit 2. The case with no qualifying activity is covered by
  `test_date_without_every_endpoint_and_other_usage_errors`, and `main` maps it to exit 2.
- `make check` green, and the check fails on every rule: I did not re-run `make check` (the gate). The committed
  samples give 0 findings (`check.sample_findings('resources/samples', redact_rules('.'))`; there is no local
  `resources/redact.json`, so it ran with 0 rules).
- SamplesTest has one red proof per rule, and no finding message contains the offending value: NOT met. Finding 1
  breaks the second half.
- test_samples.py cases: met as listed. The gaps in Finding 2 are beyond what the brief lists, except the stdout
  counts.
- DATA.md and Makefile help: met. `make help` shows `samples` with FROM/DATE, and DATA.md describes the layout and
  the rules.
- `make check-task`: this runs after the falsifier, so it is not assessed here.

### Observations
- Rule gaps the brief's table allows, so none of them is a NO-GO. The check passes:
  - duplicate JSON keys: `{"startLatitude": 52.12, "startLatitude": null}` gives 0 findings, because `json.load`
    keeps the last value.
  - an id stored as a float (`1234567890.0`).
  - names under keys that are not on the name list (`firstName`).
  - a symlinked directory: `os.walk` does not follow it, and it is skipped silently.

  An `object_pairs_hook` that rejects duplicate keys would close the first one cheaply.
- `devices.json` `[].deviceSettingsFile` holds a uuid that is not synthetic, inside a file name
  (`…Settings…_<uuid>.json`), plus a 7-digit run in it. Its shape suggests a product settings-schema id rather
  than a
  personal one. No rule covers a uuid under a key that does not end in uuid.
- The local run used no redact rules (`resources/redact.json` is absent). I compared the source's name, location,
  image, birth and GPS values with the committed samples by JSON path only. There were no owner-name or place hits.
  The only matches were device product names (device `displayName` equals `productDisplayName`), CDN URL words and
  one coincidental 7-character numeric prefix in `elevationLoss`.

### Not reviewed
- `make check` and `make check-task` were not re-run (they are the gates). I did not inspect every key path of the
  25 samples by eye: I looked at a filtered list of about 250 of the 1309 paths, and scanned the values for big
  integers, uuids and URLs.

## Round 2 — 21520b0 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran `exp1.py` against 21520b0, using a one-word redact-rule key with a nested id and with a
scalar value that matches the rule. I expected `<key>` in every finding. Both cases now give `$.<key>` and
`$.<key>.deviceId`, and the name is not in any message. I re-applied all 11 mutations from Round 1, adjusting M1 to
revert the fix (`text_problem(key, [])`), and ran `unittest discover -s tools/tests -p 'test_[cs]*.py'`. Every mutation
now turns a test red beyond the 3 baseline environment errors (the worktree has no `.venv` for ruff). That includes
the six that survived in Round 1: M1, M2, M3, M5, M8 and M10.
### Findings
none
### Done-when
- Round 1 item "no finding message contains the offending value": met now. Evidence: `exp1.py` above and the new
  test `test_a_one_word_key_matching_a_redact_rule_is_not_shown`.
- Stdout counts: now asserted (`[("daily payloads","3"),("profiles","3"),("activity meta","2")]` on the fixture). A
  regeneration from `../FitnessHealth/data` at 21520b0 still prints 20/3/2 and leaves the committed samples
  byte-identical (`git status` clean in the worktree).
- The other items are unchanged since Round 1 (met). `make check-task` comes after this round.
### Observations
Same as Round 1, not acted on, as agreed: duplicate JSON keys, float ids, `firstName`-style keys, symlinked
directories, and the uuid inside `deviceSettingsFile`.
### Not reviewed
`make check` was not re-run (the implementer reports it green).
