# M0.17 — falsifier

## Round 1 — f774656 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I built sample zips that hold the clean scrubbed invented FIT under the right name, with a meta file
beside them, and added an invented e-mail-like string in four places: the zip comment, a member comment, a member
extra field, and bytes in front of the zip. I expected `check.sample_findings` to report each one, because
`check_content` skips binaries and the samples check is the only guard. All four gave `[]` (no finding). Next I gave a
kept field number a string or array type (record 3 as a 23-byte string, record 5 as a uint32[6], both holding the
string): `[]` again. I also ran 15 one-line mutants of fit.py/check.py/samples.py against test_fit, test_check and
test_samples. Removing the `size % element` definition check (M1) or the `architecture > 1` check (M2) left every test
green (the worktree's 3 ruff errors were there before the mutants too). The other 13 went red, apart from the
near-equivalent mutants listed below.

### Findings
1. The check accepts a zip carrying arbitrary text outside the FIT member: archive comment, member comment, extra
   field, prepended bytes (and by the same code path, bytes after the end record). The brief says the check "fails on
   anything a scrub would remove", and samples.py never writes these (no comment, fixed metadata). Nothing else in
   `make check` reads binary files, so a hand-edited or wrongly generated zip with a name or e-mail in it would pass
   the gate. Shown by `/tmp/autonomics/Autonomics/f/attack.py` (lines "zip comment", "bytes prepended", "extra field",
   "member comment": `findings=[]`). Smallest fix: in `zip_findings`, fail with a `zip:` rule (no value shown) when
   `archive.comment`, any `info.comment` or `info.extra` is non-empty, when `infolist()[0].header_offset != 0`, or
   when the file size is not `start_dir + central directory size + 22`. Add one red proof per case to
   `SamplesZipTest`.
2. The brief says "No string or byte-array field is kept", but `fit.dropped` keeps a field because of its number
   alone. A kept number with a string/byte base type, or an array of a kept numeric field, passes both the scrub and
   the check unchanged (attack.py "kept record.3 typed string" and "kept record.5 as 6-element array" give `[]`). The
   committed files do not have this (all kept fields are numeric with the profile's size, except time_in_zone arrays,
   which are allowed). The check is still blind to it. Smallest fix: in `dropped`, treat a field whose base is 7 or 13
   as dropped even when its number is kept. The test is a string at record 3 that must be blanked and reported by
   `unclean`.
3. (tests) The walker guards `size % element` (fit.py `entries`) and `architecture > 1` (`define`) are not covered:
   mutants M1/M2 survive. M1 matters. Without it, `blank()` returns fewer bytes than the field holds, so the slice
   assignment in `scrub` shrinks the file, which breaks the "sizes never change" design. Smallest fix: two
   `assertRaises(fit.FitError)` cases (a uint16 field of size 3, an arch byte of 2) in
   `test_a_bad_crc_a_truncation_and_an_unknown_local_type_are_errors`.

### Done-when
- make samples exits 0, prints the counts plus `activity zips 2`, writes 27 files, re-run clean: met with the
  deviation. `samples.py --from ../FitnessHealth/data --date 2026-11-18 --repo <tmp>` exits 0 and writes 27 files.
  Both zips are byte-identical to HEAD; only 3 profile JSON files differ, which is source drift as claimed. Without
  DATE (the literal Done-when command) a newer day is picked and 25 files change. See Observations.
- make check green with the committed zips, the samples check fails on each Design "Check" rule: met for the listed
  rules (`check.sample_findings('resources/samples', rules)` -> `[]`; 27 tracked files). It is NOT met for the Goal's
  "anything a scrub would remove" (Findings 1 and 2). make check itself was not re-run by me.
- test_fit.py (red first, both headers, both orders, compressed, developer, chained, kept bytes, invalid fill, CRC,
  errors): met. The tests are read and pass, and mutants M3, M5, M7, M8, M13, M14 and M15 go red.
- test_samples.py (synthetic names, fixed metadata, secrets asserted present then absent, developer FIT not
  selected, unclean exits 1): met. Mutant M6 (multi-member source accepted) goes red.
- test_check.py, one red proof per rule next to a clean zip, no value shown: met for the implemented rules. Mutants
  M9 and M10 go red.
- Manual garmin_fit_sdk proof: claimed for the report, not re-run by me. I did inspect the committed zips myself: one
  member each, no comment, no extra field, fixed date and attributes, `unclean == []`, no developer field, 0 serial
  secrets left, and no kept string or byte field. Every kept number matches its SDK profile name (checked against
  ../FitnessHealth's profile.py).
- DATA.md and the samples.py docstring describe the FIT scrub: met. make check-task: not run yet (after the stamp).

### Observations
- Deviation (2), the serial raw search limited to uint32z/uint64z values of 2^24 or more: accepted. A raw search for
  2-byte ANT ids would refuse by chance, and `unclean` blanks the field itself structurally.
- Deviation (3): the Done-when command without DATE no longer reproduces the committed JSON (source drift since
  M0.8). The report should say that `DATE=2026-11-18` is the reproducing command.
- One-byte channels the check does not inspect: the definition reserved byte and the 3 reserved bits of a field's base
  type byte (attack.py "definition reserved byte", "base type reserved bits": `[]`). Real Garmin files hold 0 there.
  An optional check: reserved byte == 0 and `base & 0x60 == 0`.
- Mutant M4 (`end + 2 > len` turned into `end > len`) would turn a 1-byte-short file into a `struct.error`, which
  `fit_findings` does not catch. HEAD is right. M11 and M12 are near-equivalent: the name rule or the clean-FIT id
  search still fires.
- Event field 3 (`data`, uint32) and activity field 5 (`local_timestamp`, which gives the timezone) are kept as the
  brief lists. That is fine under D1 A.

### Not reviewed
make check and make check-task (not mine to run). I did not re-run the garmin_fit_sdk series-equality script myself.

## Round 2 — 85b2234 (re-check of round 1)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I re-ran the round-1 attacks (`/tmp/autonomics/Autonomics/f/attack.py`): archive comment, member
comment, extra field and prefix now each give the `zip:` rule without showing the value, and a string at record 3 now
gives `$.m20.f3`. I mutated each new check line once (TEXT_TYPES clause, size check, header_offset, extra, member
comment, archive comment, plus the two walker guards M1/M2): all 8 mutants go red. Then I tried to get round the new
size check in two ways (`/tmp/autonomics/Autonomics/f/attack2.py`). (a) I put the invented e-mail-like string between
the member data and the central directory and moved `start_dir` in the end record by the same amount. (b) I put it in
an extra field of the local header only, leaving the central directory without one, and moved `start_dir` to match.
I expected a `zip:` finding for both. Both gave `findings=[]`: the member still reads back equal to the clean FIT and
the string is in the file bytes.

### Findings
1. The zip still carries text the check does not see. `zip_extra_findings` sums the central directory and the end
   record, but it never accounts for the space from the member's local header to `start_dir`. Neither a gap there nor
   a local-header extra field is found (`.venv/bin/python /tmp/autonomics/Autonomics/f/attack2.py`: the "gap before
   central dir" and "local-only extra field" lines show `findings=[]`). Smallest fix: read the local header
   (`struct.unpack_from("<HH", raw, 26)` gives the name and extra lengths) and require:
   - the local extra length is 0;
   - `flag_bits & 0x08 == 0` (no data descriptor);
   - `start_dir == 30 + len(name) + info.compress_size`, with `header_offset == 0` checked as already.

   Add a red proof for each attack to the existing test.
2. Still open from round 1, finding 2: the second half of that attack, a kept numeric number given as an array
   (record 5 as uint32[6] holding the string), still gives `[]`. The text-type fix only covers bases 7 and 13. A real
   Garmin file does not do this, and Finding 1 is the blocking one, but it is the same blind spot of the only guard.
   Smallest fix: in `dropped`, also drop a kept field whose size is more than one element, except in message 216,
   whose zone arrays are kept on purpose. Add a test.

### Done-when
- Zip and check items: Finding 1 still stands. The other items stand as in round 1. I did not re-run
  `make check` (claimed green). The committed zips still give `sample_findings == []` at HEAD.
- test_fit and test_check: the new tests bite (mutants R1–R8 red).

### Observations
- The definition reserved byte and the base-type reserved bits are still not inspected (unchanged, optional).

### Not reviewed
make check, make check-task, the garmin_fit_sdk proof.

## Round 3 — 2dbb321 (re-check of round 2)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I re-ran attack2.py: the gap-before-central-directory and local-only-extra zips now each give the
`zip:` rule. The round-1 array attack (record 5 as uint32[6]) now gives `$.m20.f5`. I mutated each new line once (S1
local extra, S2 data descriptor, S3 `start_dir == entries`, S4 the ARRAYS exception, S5 size == element, S6 the set
225 exception). S3 to S6 go red. S1 and S2 survive, but they are equivalent mutants: a local extra field or a data
descriptor also moves `start_dir`, so S3 catches both. Then I appended the invented e-mail-like string inside the
member's compressed data, after the final deflate block, and raised both compressed sizes and `start_dir` to match
(`.venv/bin/python /tmp/autonomics/Autonomics/f/attack3.py`). I expected a `zip:` finding. It gave `findings=[]`:
`zipfile` reads the member back equal to the clean FIT and ignores the bytes after the end of the deflate stream,
while the string is in the file bytes.

### Findings
1. The check misses text after the end of the deflate stream inside the member. `attack3.py`, line "bytes after deflate
   end in member": `findings=[]`, `secret=True`. This is the same class as rounds 1 and 2: committed zip bytes the
   check never looks at. Smallest fix, in `zip_extra_findings` or `zip_findings`:
   - require `compress_type in (ZIP_STORED, ZIP_DEFLATED)`;
   - for deflate, read the `compress_size` raw bytes at `30 + len(name)`;
   - run them through `zlib.decompressobj(-15)` and require `d.eof and not d.unused_data`.

   Add one red proof built this way to SamplesZipTest.

### Done-when
- Zip and check items: Finding 1 still stands. The other items stand as in rounds 1 and 2, and the committed zips
  give `sample_findings == []`. I did not re-run `make check` (claimed green).

### Observations
- The set 225 exception (fields 7 and 8) is safe. In the SDK profile these are the arrays `exercise_category` and
  uint16 `category_subtype`, and in the committed file they are uint16[3] (enum codes, not text). The exception is
  limited to these two field numbers, and the rule now drops strings, bytes and other arrays. S6 proves the test needs
  it.
- Fixed-size header fields can still carry a few bytes, for example the 4-byte `external_attr` of the central
  directory and the local-header time and version fields (attack3.py "external_attr channel": `[]`). These are not
  free text. Optional: compare them with the fixed values `samples.fit_zip` writes.
- The FIT definition reserved byte and the base-type reserved bits are still unchecked (unchanged, optional).

### Not reviewed
make check, make check-task, the garmin_fit_sdk proof.

## Round 4 — 27b05a7 (re-check of round 3)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round-3 attacks against 27b05a7 (script attack4.py in the scratch
directory). The string after the end of the deflate stream and the `external_attr` channel now each
give the `zip:` rule, without
the value. Then I attacked the two fields `zip_split` blanks. The central compressed size set to `who@`, `0x7fffffff`
or `cs+1` is refused as unreadable. The end-record `start_dir` set to `who@` is refused too. I also re-encoded the
member stream: zlib level 0 (stored), level 1, and a sync-flush prefix. Each is accepted, as the design intends,
because it is portable across zlib builds and holds no free bytes. A stream with no final block (sync flush only) is
refused (`eof.py`). An invented e-mail string in a truncated dynamic-block header after the stream fails to inflate
(`invalid code lengths set`). I mutated each new line of `zip_extra_findings` once (`mut5.sh`, SamplesZipTest). These
go red: dropping `unused_data`, dropping the header comparison, dropping the tail comparison. These survive:
dropping `inflater.eof` (N2) and dropping `decompress(stream) == data` (N5). The committed samples still give
`sample_findings == []`, and all 265 tools/tests pass in the main tree.

### Findings
none

### Done-when
- Round-3 Finding 1 (bytes after the deflate stream): met. attack4.py "r3: bytes after deflate end" gives the `zip:`
  rule, and the new test case goes red when the `unused_data` line is removed (N1).
- The optional fixed-header observation: met. `external_attr` and the local time give the `zip:` rule. The test covers
  both, and N3 and N4 are red.
- The committed zips give no findings: `check.sample_findings('resources/samples', []) == []` at 27b05a7.
- The other items stand as in rounds 1 to 3. I did not re-run `make check` (claimed green).

### Observations
- N2 (the `eof` clause) is not covered by any test. It is load-bearing: a stream ending in a sync flush with no
  final block inflates to the data, and only `eof` rejects it (eof.py). I found no way to put readable bytes into that
  gap, because a truncated block header holding text fails to inflate. Optional: add a "no final block" case built
  with `zlib.compressobj(9, DEFLATED, -15)` and `flush(Z_SYNC_FLUSH)`.
- N5 is near-equivalent. `data` comes from `archive.read` over the same stream, so the two can differ only when the
  central and local compressed sizes differ. A central size of `cs-1` (a byte with no output) is accepted. That is
  a numeric field holding a value one or two below the true size, not a text channel.
- The stream's own encoding is not fixed: the literal/match choices and the Huffman tables can carry bits, but not
  readable text. Fixing it would mean comparing with zlib's exact output, which makes committed samples depend on the
  zlib build, and the implementer chose not to. I agree with that choice for this threat model.
- The expected header comes from the running Python's `zipfile` (3.15.2 here). If a future Python changes the version
  or flag fields `zipfile` writes, `make check` would fail on the committed zips, and `make samples` would fix it.
  The defaults have been stable for years. No action now.
- The FIT definition reserved byte and the base-type reserved bits are still unchecked (unchanged, optional).

### Not reviewed
make check, make check-task, the garmin_fit_sdk proof. I checked portability only on this machine's zlib (1.2.12):
the check compares inflated data, not compressed bytes, so another zlib build cannot change the result.

## Round 5 — b180db2 (re-check of round 4)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I regenerated the samples into my worktree at b180db2 with
`tools/samples.py --from ../FitnessHealth/data --repo <worktree>`. It printed day 2026-12-06, 20 daily payloads,
3 profiles, 2 metas and 2 zips, exited 0, and left `git status` clean, so the commit reproduces byte for byte. Then I
searched the committed samples for real values from the source archive (`/tmp/autonomics/Autonomics/f/leak.py`,
`leak2.py`). The search covered the raw files plus both inflated FIT members, and its tokens were:
- every activity id in the archive (4452 files), as text and as packed uint32 and uint64;
- every id, serial, unit, uuid, owner or number value in the source user_profile, devices, personal_records, day
  files and the two source metas (25167475975 and 25293849463, matched through startTimeGMT);
- every string of 4 or more characters from those files;
- the 4 `fit.secrets` of each source FIT.

I expected a hit if any real value had slipped through. None did:
- No id, serial, secret, e-mail, home path or user-profile string was found.
- The meta start and end latitude and longitude are null.
- `fit.unclean` and `fit.secrets` are empty on both members.
- The only id-like hit, 1796540382000, is `sleepStartTimestampGMT` (a time); the sleep `id` itself is the placeholder.
- The other string hits are device model names, part numbers, Garmin CDN image URLs and enum keys, which are public
  product data and were committed before too.

`check.sample_findings('resources/samples', redact_rules)` gives `[]`. No source, test or deploy file pins
2026-11-18 any more: `git grep` finds only the POC report range in the docs, synthetic Seeder test names, and the
Makefile help example.

### Findings
none

### Done-when
- Re-running `make samples` leaves the tree clean: met (the worktree regeneration above is byte-identical).
- No personal data in the new samples: met (leak.py and leak2.py found no real value; the samples check gives `[]`).
- The changed profile files: met. user_profile changes only the lactate threshold speed, the LT timestamp and the
  order of the training days. personal_records changes one PR value and its dates. In devices.json the capability
  list is reordered and the serials, unit ids, device ids and display names are placeholders.
- Nothing else pins the old date: met. I did not re-run `make check` or `make test` (claimed green, 280/280).

### Observations
- b180db2 is cosmetic. MockGarmin serves its own hand-written `Samples/daily-summary.json`, with 8421 steps, and
  echoes the requested date, so the test passes for any date and does not read resources/samples.
- The Makefile help still gives `DATE=2026-11-18` as the example. That is harmless, but `DATE=2026-12-06` would
  reproduce the committed set.
- resources/samples holds 27 tracked files, as before. The "41 files" in the claim matches the diff entries, not the
  file count.
- No `resources/redact.json` exists locally, so the samples run had only the built-in rules. The leak search above
  covers what those rules would have caught.

### Not reviewed
make check, make test, make check-task (claimed or not mine to run), the garmin_fit_sdk read of the new FITs.
