# M6.53 — falsifier

## Round 1 — ecff78d (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I mutated `GetActivityAsync` in the scratch worktree to skip the shared strength-sets read; I
expected the new equality test to go red; it failed 1/1, and after restore it passed. Goldens are 20/20 with only
the strength-detail baseline moved; both grep counts match the claim.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Mutation: detail skips sets read | Done-when 5; fix: ActivityStore.cs:56 | caught: red 1/1; green after restore |
| E2 | New test deep-compares whole node; run at HEAD | Done-when 1 | caught: green; E1 shows it reddens |
| E3 | `grep -c "e.Z5S"` at BASE via git show, and HEAD | Done-when 2 | caught: 2 at BASE, 1 at HEAD |
| E4 | ApiGoldenSnapshotTests at HEAD; diff --stat | Done-when 3 | caught: 20/20; one golden moved |
| E5 | Read API.md and IActivityStore doc hunks | Done-when 4 | caught: blob-db sentence and doc present |
| E6 | `git diff --stat 887112e..ecff78d` | Done-when 6; scope | caught: five scoped files only, no SPA |
| E7 | Run detail: empty sets path | bug class: detail empty-lookup path | caught: run golden unmoved |
### Findings
none
### Outside the change
none
### Done-when
- New equality test in ActivitiesComponentTests.cs, whole-node comparison, red at BASE / green after —
  met: succeeded 1 at HEAD (E1/E2); the red-at-BASE leg is the mutation E1 and the implementer's BASE run.
- `grep -c "e.Z5S"` prints 2 today, 1 after — met: 2 at 887112e, 1 at HEAD (E3); one row type, one `Select`,
  one mapper, one reader in the diff.
- Golden re-accepted; the other two activity goldens do not move — met: 20/20 green, only the strength-detail
  baseline in the diff (E4).
- API.md blob-database sentence and the `GetActivityAsync` doc — met: both hunks in the diff (E5).
- Falsifier experiment in the scratch worktree — met: E1, mutation red then restore green.
- SPA item: none — met: no SPA file in the diff (E6).
- `make check` claimed GREEN (not re-run per role); `make check-task` runs after this GO by design.
### Observations
none
### Not reviewed
Analytics unit suites (`ActivityListTests`, `ActivityDetailTests`) not re-run — no Analytics code changed and
the claim reports them green; `make check`/`make check-task` not re-run per role.
