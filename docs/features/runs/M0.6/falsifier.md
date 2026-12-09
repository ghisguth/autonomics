# M0.6 — falsifier

## Round 1 — 671f9f4 (first pass)
**CODE:** NO-GO
**Class:** tests
**TASK:** GO
**Experiment:** In the falsify worktree I inverted the orphan predicate in `ActivityFitBlobSeedTable.Note`
(`&& !withSummary.Contains(id)` -> `&& withSummary.Contains(id)`); I expected
`SeedAndBlobsSeedShouldAgreeOnFitSha256Async` to go red; all 6 BlobsSeed tests stayed green.
Then `orphans == 0 ? null` -> `orphans < 0 ? null` (the note on every
run, "0 zips have no <id>_meta.json"): all 26 component tests green. Control: merge `@now` -> `now()` went red
(LoadEveryZipVerbatim..., UpdateOnlyAZip...), so the harness bites.
### Findings
1. The orphan note is proven only by "note present / note removed". In the agreement fixture the zips are 42 (meta)
   and 44 (no meta), so the inverted predicate also counts 1 and prints the same "1 zips have no <id>_meta.json"; and
   no test asserts the note is absent when every zip has a meta. Either regression would print a false line on the
   real archive (inverted: "1,493 zips have no <id>_meta.json"). —
   the BlobsSeedComponentTests class run with the mutation above: 6/6 pass. — smallest fix: in
   the agreement test add a second zip with meta (e.g. `AddZip(41, "first")`) so the inversion counts 2, and in
   `BlobsSeedShouldLoadEveryZipVerbatimWithItsSha256Async` (all zips have meta) assert
   `run.Output.ShouldNotContain("have no <id>_meta.json")`.
### Done-when
- Live load (DRY_RUN, +1,493, `1493|104712609`, sha mismatch 0) — met: re-queried the local blob DB:
  `1493|104712609|<max created_at>|0`. The make runs themselves taken from the claim (not re-run: cluster lock).
- Agreement — met: `psql -At` dumps of `garmin_activity_raw` (fit_sha256 not null) and `activity_fit_blobs`, 1,493
  lines each, `diff` empty.
- Second run unchanged — met: a `blobs-seed --dry-run` of the HEAD build against the local blob DB prints Before
  1,493, Inserted 0, Updated 0, Unchanged 1,493, DRY RUN, exit 0, no orphan note; the real second run is from the claim.
- Red at BASE, green after, the six named tests — met (claim's red run; the six exist with the named assertions; 26/26
  green at HEAD in my worktree). The note part of the agreement test is weak, see Finding 1.
- `make check`, `make check-task` — check from the claim; check-task runs after this verdict.
### Observations
- Brief asks for orphan ids at Debug level; not done (the claim says so). Not a Done-when item.
- Duplicate-sha detection is done in C# during staging, not with the brief's `GROUP BY sha256 HAVING count(*) > 1`;
  equivalent outcome, tested.
- `Total` (progress denominator) = all zips including invalid names; no test pins it (cosmetic).
- `/tmp` vs `/private/tmp`: a worktree built through the `/tmp` path loses `.editorconfig` (SA1101 errors); build
  through `/private/tmp`. Harness note, not this task.
### Not reviewed
A zip equal to a stored blob of another id (UNIQUE violation -> exit 1) was not exercised; the COPY/command timeouts
were not exercised (not unit-testable, per the claim).

## Round 2 — f54a200 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** On f54a200 in the falsify worktree I re-applied both Note mutants from round 1. With the orphan check
flipped (`!withSummary.Contains(id)` -> `withSummary.Contains(id)`) I expected red, and 2 of 26 tests failed:
`SeedAndBlobsSeedShouldAgreeOnFitSha256Async` (the flipped check now counts 2) and
`BlobsSeedShouldLoadEveryZipVerbatimWithItsSha256Async`. With the note printed every time (`orphans == 0 ? null` ->
`orphans < 0 ? null`) I expected red, and 1 of 26 failed: `BlobsSeedShouldLoadEveryZipVerbatimWithItsSha256Async`
(the new ShouldNotContain). Unmutated f54a200 passes 26/26.
### Findings
none
### Done-when
- Live load, agreement and second-run items: unchanged since round 1 (f54a200 changes only tests; no production code
  changed), so they are still met.
- Red at BASE, green after: the six tests are still present; the agreement test's counts were updated for the extra zip
  41 (3 blobs, 2 non-null fit_sha256, [3,0,1,2,3] after the rewrite) and are consistent with the fixture. 26/26 green.
- `make check`: from the claim. `make check-task` runs after this verdict.
### Observations
Round 1's observations still apply (orphan ids are not logged at Debug, the duplicate check runs in C#, nothing pins
the progress total).
### Not reviewed
Same as round 1 (a zip equal to a stored blob of another id; the timeouts).
