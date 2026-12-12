# M2.29 — falsifier

## Round 1 — 54a98096 (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** In `worktrees/falsify-M2.29` I made two Edits to `deploy/kustomize/prod/kustomization.yaml`, one at
a time, and ran `SyncScheduleTests` after each. I restored the file with `git restore` before the next Edit. I expected
each Edit to turn `ProdKustomizationShouldListEachCronJobOnceAndNoOther` red. (1) I added a `replacements:` target
`select: kind: CronJob` with fieldPath `spec.schedule`: red, 1 failed / 15 passed. It failed at line 116, "patches or
replaces a CronJob outside resources", and the message ends with `Together`. (2) I added a `patches:` entry with
`target: name: garmin-sync-day` that sets `/spec/suspend`: red, 1 failed / 15 passed. It failed at line 119, the
per-job name loop, "garmin-sync-day is named outside resources". So the name loop does its own work: this patch never
says "CronJob". I restored the file: 16/16 green and `git status --porcelain` empty. (3) An extra probe beyond the
brief: the same patch with `name: garmin-sync-d.*` stays green, 16/16 (see Observations).
### Findings
none
### Done-when
- The falsifier adds a `replacements:` target of kind CronJob, then a `patches:` entry naming `garmin-sync-day`.
  Each makes the test fail, and green comes back after the restore. Met, see the Experiment: steps 1 and 2 are red,
  and the run after the restore is 16 passed.
- `SyncScheduleTests` pass — met: `dotnet test --project src/Autonomics.Tests --filter-class "*SyncScheduleTests"`
  at 54a98096 gives 16 passed, 0 failed.
- `make check` GREEN: this is the implementer's claim, and I did not re-run it (see Not reviewed).
- The diff names only the test file. Met: `git diff --stat <base>` lists only
  `src/Autonomics.Tests/ReadModels/SyncScheduleTests.cs`, 7 lines added and 1 removed. The `// passes-at-base:` line
  is kept, and its reason now covers patches and replacements.
### Observations
- The guard is lexical. It still misses a `patches:` or `replacements:` target that reaches a CronJob by regex
  (`name: garmin-sync-d.*`, proven green above), by `labelSelector`, or through a `path:` patch file whose content
  names the job. The brief asks only for "names `CronJob` or a CronJob name", so this is not a TASK defect. A
  follow-up could render with `kustomize build` and compare the CronJobs that come out, if the residual risk matters.
- Any future comment outside `resources:` that mentions "cronjob" will trip the test. That is acceptable strictness.
### Not reviewed
`make check` was not re-run by me. `make check-task` runs it next.
