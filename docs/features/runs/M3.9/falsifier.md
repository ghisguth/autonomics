# M3.9 — falsifier

## Round 1 — 2c2cafd3 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** I ran `backup-pull.sh` with stub `kubectl`/`docker` and
`BACKUP_PULL_DIR=/tmp/nx-m39/../autonomics/Autonomics/worktrees/falsify-M3.9/bk` (an absolute path whose `..`
follows a folder that does not exist yet, leading back into a checkout); I expected
`REFUSED ... inside the repository`; it exited 0,
`pulled 20261209-030000 into /private/tmp/nx-m39/../autonomics/.../falsify-M3.9/bk/...`,
created `/private/tmp/nx-m39`, and `git status` in that checkout showed `?? bk/` holding both dumps (committable).
Also: four mutations in my worktree each went red (pairing `|| complete=0` -> `|| true`: the newest-pair test;
prune `name != stamp` -> `true`: the prune test; db-restore `got != want` -> `false`: the FROM mismatch test;
`rm -rf "${partial}"` -> `:`: 3 BackupPull tests). Under `/bin/bash` 3.2.57 (the `bash` on PATH) the 69 tests pass;
a `BACKUP_PULL_DIR` with spaces pulls and then reports `up to date`; a failing `cat` exits 1 and leaves no folder.
### Findings
1. The repository guard is not canonical: the `while [ ! -e ]` walk keeps `..` components verbatim in `tail_path`,
   so `dir` = `realpath(existing)` + `/<missing>/../<path into the repo>` never has the repository prefix, yet
   `mkdir -p` and the kernel resolve it into the repository. Done-when 2 says the canonical path is what is compared
   and "a dump can never be committed". — reproduce: `BACKUP_PULL_DIR=/tmp/<missing>/../<path to repo>/bk` with
   the stubs of `BackupPullScriptTests` — smallest fix: refuse any `.` or `..` component before the walk
   (`case "/${raw}/" in */./* | */../*) refuse ...;; esac`, or canonicalise again after `mkdir -p`), and add that
   path to `test_a_folder_inside_the_repository_is_refused_before_any_call` (it must also leave no new folder).
### Done-when
- `make backup-pull` + script steps 1-6 — met: tests (stubbed pod read-only `Directory`, trap delete, newest
  complete pair with exact `grep -Fx`, up-to-date via `shasum -c`, re-pull of a damaged folder, size/sha/
  `pg_restore --list` in docker `:ro`, `.partial` then `mv`, prune with KEEP and never the just-pulled stamp);
  mutations above go red. Prod lock via `AUT_LOCK_prod`/`resource-lock.sh` as in sync-e2e.
- `BACKUP_PULL_DIR` canonicalised and compared with the repository — NOT met: Finding 1 (relative path and symlink
  cases are refused, a `..` after a missing component is not).
- `make db-restore FROM=` — met: refusals before any call (both set, missing, directory, no SUMS, no entry), staged
  `restore-from-<pid>-<name>.partial` -> sha256 -> `mv` -> `pg-restore.sh` unchanged -> `rm -f` in the trap;
  `RESTORE_OVERRIDES` is `DirectoryOrCreate`, pull pod stays `Directory` + `readOnly`. Deviation (logic in
  `db-restore.sh`, not the Makefile) is sound: that script already held the recipe's logic.
- `BACKUP-RESTORE.md` "Off-host copy (manual)" — met: steps, env vars, manual-only, habit, restore from the Mac copy,
  disk-loss path, drill line, same-disk paragraph names M3.9.
- Red tests first — met per claim (red at da6fdcd); `test_nothing_runs_it_automatically` covers the manual-only trap.
- `make check` / `make check-task` / user's prod run — not mine to run (check-task follows the stamp; the user runs
  prod).
### Observations
- The up-to-date check accepts a `SHA256SUMS` with enough lines that verify, without checking the names are the
  expected `<db>-<STAMP>.dump` files; only reachable by hand-editing the folder.
- A `BACKUP_PULL_DIR` containing `:` would break `docker run -v "${dir}:/d:ro"`; refusing it costs one `case` arm.
- The `FROM` `SHA256SUMS` lookup takes field `$2`, so a file name with a space never matches (refused, safe).
### Not reviewed
Real `kubectl exec` stream behaviour and Rancher Desktop docker mounts (stubs only, by rule).

## Round 2 — 1ef49931 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round 1 escape and tried other bypasses with the stubbed `backup-pull.sh` at 1ef49931:
`/tmp/nx/../<checkout>/bk` and a trailing `/` are refused (REFUSED, empty or `..` parts); `~/x` is refused as not
absolute; a case-changed path (`/private/tmp/AUTONOMICS/autonomics/worktrees/falsify-m3.9/bk`) is refused because
macOS `realpath` returns the on-disk case; a dangling symlink into the checkout (`<scratch>/dl1/x` and
`<scratch>/dl3` -> `<checkout>/notyet*`) exits 1 at `mkdir -p` with nothing written into the checkout. Then I
mutated the new guard (dropped `*/../*` from the `case`): `test_a_folder_inside_the_repository_is_refused...` went
red (2 failures). Reverted, the full `test_manifests.py` runs 69 OK; `git status` in the checkout stays clean.
### Findings
none
### Done-when
- `BACKUP_PULL_DIR` canonicalised and compared with the repository — now met: round 1 escape refused, test covers it
  and was red against the 2c2cafd3 script (claim) and goes red when the guard arm is removed (my mutation).
- The other items — met as in round 1; only `backup-pull.sh` and its test changed since 2c2cafd3.
### Observations
- A dangling symlink as `BACKUP_PULL_DIR` (or an ancestor of it) is not refused up front: it is treated as missing,
  the pod starts, then `mkdir -p` fails with a bare `mkdir: ... No such file or directory` (exit 1, safe, nothing
  copied). A `[ -L ]` check in the walk would refuse it before any call with a clearer reason.
- A trailing `/` is refused as an "empty part"; harmless, the message names the cause.
### Not reviewed
Real `kubectl exec` and Rancher Desktop docker behaviour (stubs only, by rule).

## Round 3 — 6bb767b8 (re-check of round 2, on main after landing)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In my worktree at 6bb767b8 I replaced `fail "${file}: pg_restore --list cannot read the copy"` with
`true` in `backup-pull.sh` and ran `test_an_unreadable_archive_fails_and_leaves_no_folder`; I expected red; it went
red (`'pg_restore --list cannot read the copy' not found in '... printed nothing'`). Then I moved the script away
(as at BASE): red again with `1 != 127`. Restored, the full `test_manifests.py` is OK.
### Findings
none
### Done-when
- Unchanged since round 2: `git diff 1ef49931 6bb767b8 -- deploy` is empty (no production code changed), and the
  only new commit tightens one test, which now fails without the script and without its failure line.
### Observations
none
### Not reviewed
Real `kubectl exec` and Rancher Desktop docker behaviour (stubs only, by rule).
