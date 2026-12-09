# M1.4 — falsifier

## Round 1 — 8b00821 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I ran the upload on a real Kestrel server (throwaway probe in my worktree:
`factory.UseKestrel(0); factory.StartServer();`) with a 5 MiB + 1 byte file and a 6 MiB file. I expected 413 for both.
5 MiB + 1 gave 413, but 6 MiB gave a 400 ("One or more validation errors occurred.", "Failed to read the request
form. Request body too large. The max request body size is 5308416 bytes."): no 413 and no stable problem `type`. I
also changed the projector's span check to cover only a span's endpoints
(`s.First == t || t == s.Last`). Analytics `ProjectShouldDropAReadingTheNewestUploadLacksInsideItsSpan` and the
component tests `AReadingDeletedFromTheNewestFullExportShouldDisappearAsync` and
`OverlappingUploadsShouldLetTheNewestWinInsideItsSpanAsync` went red, as they should. Last, I uploaded a scale CSV
with a NUL character in its Remarks cell and expected 400. It threw
`Npgsql.PostgresException 22021: invalid byte sequence for encoding "UTF8": 0x00` from
FitIndexUploadService.cs:69, which is a 500 in the app.

### Findings
1. **Over 5 MiB does not return 413 on the real server.** `[RequestSizeLimit]` and `[RequestFormLimits]`
   (5 MiB + 64 KiB, FitIndexController.cs:40-41) make MVC form binding fail before the action runs. Kestrel then
   returns a generic 400 validation problem. Only files between 5 MiB and 5 MiB + 64 KiB reach the explicit
   `file.Length` check and get 413. This contradicts the brief ("over 5 MiB: 413") and API.md ("`413` over 5 MiB").
   The component test `UploadOverFiveMebibytesShouldBeRefusedAsync` cannot see this, because TestServer ignores the
   limits and the test uses only 5 MiB + 1. Shown by: a component test with `factory.UseKestrel(0)` that uploads 6 MiB.
   Smallest fix: map a too-large body to 413 yourself (read the form in the action inside a try/catch for
   `BadHttpRequestException` with `StatusCode == 413`, or skip form-binding limits and read the request stream with
   a counting cap). Add a Kestrel-hosted test with a file well over the cap.
2. **A valid-parsing file that Postgres cannot store gives a 500, not a 400.** `Remarks` is never parsed, so a U+0000
   there gets through validation, and the INSERT fails with 22021. Nothing is stored, but the response is an unhandled
   500 instead of the `fitindex-csv-invalid` problem. Shown by: upload
   `<ScaleHeader>\n"03/01/2026, 07:10:00",82,…,35,a\0b\n`. Smallest fix: reject `\0` in the decoded text, with the
   line and column, as a `FitIndexCsvException` in the parser or in the strict-UTF-8 step, plus a case in
   `UploadShouldRejectAnInvalidFileAsync`.

### Done-when
- Reprocess body on the real archive gives 754 rows, scale 752 / 546 and tape 2 / 2, and a second POST keeps the md5:
  met in substance. I re-ran it with a throwaway probe: the 2 archive CSVs inserted the way the seeder does
  (`ReadAllBytes`, strict UTF-8, sha256 of the bytes). It gave `"bodyMeasurementRows":754` twice, `md5 equal True`,
  `scale 752 546`, `tape 2 2`. The dev-server and `make db-seed` commands were not run (by the claim or by me).
- Re-uploading the seeded scale CSV gives 200, `alreadyStored: true`, the seeded id and still 754 rows: met in
  substance. The same probe gave a 200 with uploadId 2, kind scale, alreadyStored true, readings 752 and
  bodyMeasurementRows 754, and likewise for tape with id 1. The claim did not show this item.
- Component tests: met except "over 5 MiB: 413", which is NOT met on the real server (Finding 1). The D1 C tests (a
  deletion inside the newest span, a reading older than a partial export's span) and the D2 A `seq` test exist and go
  red under my span mutation.
- Analytics, unit and wire tests: present. I did not re-run vitest.
- Docs (DATA-MODEL.md, ANALYTICS.md, API.md): describe D1 C with the span rule and the key. API.md's "413 over 5 MiB"
  is false until Finding 1 is fixed.
- `make check` / `make check-task`: not my gate. `make check` is claimed green.

### Observations
- My worktree under `/tmp` only builds when run from its `/private/tmp` real path: the `.editorconfig` severities
  are not applied through the symlinked path. This is an environment detail and not part of this change.
- `Readings` in the response comes from a second `Collapse` of the file's readings. It matches the brief.

### Not reviewed
I did not re-run the implementer's 26 mutations, except the span one. I did not re-run vitest or the
wireContract.test.ts lock. I did not try concurrent uploads against the lock on real Kestrel.

## Round 2 — be0e0b8 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I made two changes in my worktree at be0e0b8. First, I removed `[DisableFormValueProvider]` from
`UploadAsync`, and I expected the Kestrel test to go red. Second, I changed the parser's NUL check from `'\0'` to
`'\u0001'`, and I expected the NUL cases to go red. Then I ran BodyMeasurementsComponentTests and
Autonomics.Analytics.Tests. Exactly the expected tests failed:
`UploadOverFiveMebibytesShouldBeRefusedWithA413OnARealServerAsync`,
`UploadShouldRejectAnInvalidFileAsync(name: "nul-in-remarks")`, and the NUL case of
`FitIndexCsvParserTests.ParseShouldRejectABadRowWithItsLineAndColumnButNotItsText`. With the worktree restored, the
code is as committed.

### Findings
none

### Done-when
- "over 5 MiB: 413": now met on a real server. The new Kestrel-hosted 6 MiB test is red without the fix and green
  with it. My round 1 probe showed the old behaviour, a 400 on Kestrel.
- Invalid file gives 400 with nothing stored: the NUL case is now covered, in the parser and through HTTP.
- The other items stay as in Round 1: the real-archive counts, md5 stability and the 200 `alreadyStored` re-upload
  were met in substance by my probe. Nothing they depend on changed in this diff.

### Observations
- The 413 mapping for `InvalidDataException` matches on the message text `"length limit"`, which is fragile across
  framework versions. `BadHttpRequestException` with status 413 is the main path on Kestrel, because both limits are
  equal.
- The new test sets `Expect: 100-continue`. A browser `fetch` does not send it, so for a large body without Expect
  the client may see a connection reset instead of reading the 413. This is general HTTP behaviour, not a defect of
  this change.

### Not reviewed
I did not re-run the archive probe at be0e0b8, a no-Expect upload over the cap, vitest, or the full ComponentTests
suite (I ran only the BodyMeasurements class).
