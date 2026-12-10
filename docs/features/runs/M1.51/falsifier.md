# M1.51 — falsifier

## Round 1 — a995fb35 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In worktree falsify-M1.51 I (a) changed the new catch to return
`detail: ex.Message + " | " + ex.InnerException?.Message`
(leaking the inner cause); I expected the new test to go red; it failed at FitIndexUploadComponentTests.cs:49
(`problem["detail"]` mismatch). (b) I restored the BASE 7289fbfb FitIndexController.cs (no catch); the new test failed
with
`ProjectionIntegrityException : Stored FitIndex upload 1 cannot be parsed.` escaping the in-process server (inner:
`FitIndexCsvException : Line 1: The header has neither scale nor tape columns.`), matching the red-at-BASE claim.
Restored HEAD: FitIndexUpload + BodyMeasurements classes 33 total, 0 failed.
### Findings
none
### Done-when
- Red component test in the new FitIndexUploadComponentTests.cs — met: red at BASE controller (b above), green at HEAD;
  asserts 500, `application/problem+json`, type `urn:autonomics:problem:reprocess-integrity`, exact detail
  `Stored FitIndex upload {id} cannot be parsed.`, and the body holds neither the stored-file marker nor "Exception".
- Invalid-file 400 and too-large 413 unchanged — met: the existing BodyMeasurementsComponentTests (which hold those
  cases) pass, 33/33; the controller's 400/413 branches are untouched in the diff.
- make check / check-task / report / end-task — make check claimed GREEN (not rerun, per skill); the rest follow this
  pass.
### Observations
- Scope: `BodyMeasurementsComponentTests.cs` is on the brief's Do-not-touch list but was edited. The edit is
  unavoidable: `UploadShouldStoreTheSpanOfTheFileItselfAsync` asserted the very rethrow this task removes
  (`Should.ThrowAsync<ProjectionIntegrityException>`), so it must change or fail. The change is assertion-only (now
  500),
  keeps its span assertion (nothing written), and touches no helper. Accepted as a brief oversight, not scope creep;
  the report should name it.
- The constant moved from private to public on ReprocessController rather than a neutral shared place; the brief allows
  either.
### Not reviewed
make check not rerun; full component suite not run (check-task will).
