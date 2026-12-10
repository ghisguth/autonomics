# M0.22 — falsifier

## Round 1 — a781ed7 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I looked for SDK entry points that do not wait for the warm-up and found that
`FitSampleGoldenTests.ReadTimeInZone` does `new Decode()` + `Read` directly, without touching `FitReader` or
`FitZipBuilder`. I then decompiled `Profile` (Adds are locked, reads `ContainsKey`/`TryGetValue` are not) and wrote a
throwaway probe that cleared and shrank `m_mesgLookup` by reflection, then ran the warm-up loop on one thread while 4
threads decoded the real sample through `FitScalarExtractor`, 300 times. I expected some wrong results;
there were 0 wrong
and 0 exceptions, so the gap is real in principle but I could not make it fail. A second probe showed the encoder writes
into the shared Profile templates: after a record with Speed and then one without it,
`Profile.GetMesg(Record).GetField(Speed).GetNumValues()` was 1 and a fresh `RecordMesg().GetSpeed()` returned 65535.
Finally I ran 32 concurrent full `Autonomics.Garmin.Tests` runs on a781ed7 (16 x 2): 32/32 passed, 41 tests each.

### Findings
1. The guarantee "every SDK use waits on the same type initializer" does not hold in the test assembly.
   `FitSampleGoldenTests.ReadTimeInZone` (`src/Autonomics.Garmin.Tests/FitSampleGoldenTests.cs:113-130`) decodes with
   `new Decode()` before it calls `FitScalarExtractor`, so it can run while `FitReader`'s static constructor is still
   adding entries on another class's thread. That is the same unlocked read during Add that this task fixes.
   Shown by `grep -rn "new Decode\|new Encode" src --include=*.cs` (hits outside `FitReader`/`FitZipBuilder`).
   My probe never caught it failing (0 of 300 harsh runs), so the risk is small, but this file is the only unguarded
   entry point and closing it takes one line. Smallest fix: move the `RunClassConstructor(typeof(FitReader).TypeHandle)`
   call into a `[ModuleInitializer]` in `Autonomics.Garmin.Tests`. Then every test in the assembly runs after the
   warm-up, and the `FitZipBuilder` static constructor is no longer needed. A smaller fix is to call it at the start of
   `ReadTimeInZone`.

### Done-when
- Reproduction first: no deterministic red, a rate loop instead. Met, but the evidence is weak. These are the
  implementer's numbers; I did not re-run the before state. Before the fix, 2 of 192 runs of the filtered class (24
  concurrent) failed (33.75), and 2 of 96 full-exe runs (16 concurrent) failed (92.72, 19.80). After the fix, 0 of 288
  and 0 of 128 failed. The counts are low: Fisher's exact p is about 0.16 for each pair and about 0.03 combined. The
  mechanism matches the decompiled `Profile` (lazy `InitMesg`, locked Add, unlocked reads), and in production the SDK
  is used only through `FitReader`. Scripts: `/private/tmp/claude-501/s/loop.sh`, `loop2.sh`.
- The fix removes the shared state, and the shared state is in a third-party library. Met for production (only
  `FitReader.cs` in `src/` references `Dynastream`; its explicit static constructor runs before the first `Read`) and
  for `FitZipBuilder`. Not met for `FitSampleGoldenTests` (Finding 1). No retries and no `[Collection]`.
- The Garmin test project passes 30 times in a row under the same concurrency. The implementer reports 128 of 128. I
  re-ran 32 concurrent runs (`/tmp/autonomics/Autonomics/f/loop.sh`): 32 of 32 passed.
- `make check`, `make check-task`, the report and `end-task` are the implementer's steps after this round, so I did not
  review them.

### Observations
- The SDK has a second shared mutable state the warm-up does not cover. `Mesg.Write` adds the Profile's own template
  `Field` (no copy) to a message that lacks a field the current definition contains, and `WriteField` pads it with
  `AddValue(invalid)`. After that, every `new XxxMesg()` and every decoded message of that type copies the invalid
  value. Production never encodes, and today no test encodes records with mixed field sets, so this cannot cause a
  failure now. A future test that mixes field sets in one file (for example some records with Speed and some without)
  in `FitZipBuilder` would pollute the templates for the whole process. Worth a comment in `FitZipBuilder`.
- After the fix, `ExtractionsShouldNotInfluenceEachOtherWhileRealFilesDecode` cannot fail in a single process, because
  the warm-up always finishes before it runs. It only acts as a guard when run many times with the fix removed, as its
  comment says.
- The comment in `FitReader` says the dictionary has "no lock". Adds are locked and reads are not; the conclusion is
  the same.

### Not reviewed
- I did not re-run the before-fix rate at a8ce87d myself; I used the implementer's numbers.

## Round 2 — 36c3a82 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree at 36c3a82 I added a throwaway probe test that touches neither `FitReader` nor
`FitZipBuilder`. It reads the size of the SDK's `Profile.m_mesgLookup` by reflection as its first statement, and I ran
it alone in its own process. With the new `[ModuleInitializer]` the dictionary was already full (`entries=128`). With
the attribute commented out it was empty (`entries=0`). So the warm-up now finishes before any test in the assembly
starts, `FitSampleGoldenTests.ReadTimeInZone` included, and the probe can tell the difference. I restored the worktree
and ran 32 concurrent full `Autonomics.Garmin.Tests` runs (16 x 2, `/tmp/autonomics/Autonomics/f/loop.sh`): 32 of 32
passed, 41 tests each.

### Findings
none

### Done-when
- Reproduction by rate: as in Round 1 (the implementer's numbers, weak statistically but consistent with the
  decompiled mechanism).
- The fix removes the shared state: now met. Production waits on the static constructor of `FitReader`, the only file
  in `src/` that uses the SDK. The test assembly runs the same constructor in a module initializer before any test, so
  the encoder in `FitZipBuilder` and the raw decoder in `FitSampleGoldenTests` both run after it.
  `grep -rn "Dynastream" src --include=*.cs` lists no other place that uses the SDK.
- 30 concurrent passes in a row: the implementer reports 96 of 96 (16 x 6); my 32 of 32 above.
- `make check`, `make check-task`, report, `end-task`: the implementer's steps after this round.

### Observations
- The Round 1 observation about the encoder writing into shared SDK templates still stands. It is informational only.
- The implementer will reword the "no lock" comment in `FitReader` to say reads are unlocked. If that commit lands
  after the stamp, it changes a production file, so resume me for a short Round 3 rather than reusing this GO.

### Not reviewed
none

## Round 3 — 457e7a2 (re-check of round 2)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I checked whether anything other than a comment changed since 36c3a82. `git diff --stat 36c3a82..HEAD`
lists one file, `src/Autonomics.Garmin/Fit/FitReader.cs`, with 2 lines added and 2 removed. I then listed the
added and removed lines in `src` and `tools`, ignoring whitespace and blank lines, and dropped every line that starts
with `//`. Nothing was left, so only the comment changed. The new wording, that reads take no lock and a thread
reading while another adds can get wrong values, matches the decompiled SDK: `InitMesg` adds under a lock, while
`LookupMesg` calls `ContainsKey` and `TryGetValue` without one. The Round 2 module-initializer probe and the
32 concurrent
runs still hold, because no code changed.

### Findings
none

### Done-when
- Unchanged from Round 2: every item I can check is met. `make check-task`, the report and `end-task` are the
  implementer's steps.

### Observations
- None new. The Round 1 note about the encoder writing into shared SDK templates stays informational.

### Not reviewed
none
