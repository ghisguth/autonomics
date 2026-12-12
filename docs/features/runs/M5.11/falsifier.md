# M5.11 — falsifier

## Round 1 — f031c29d (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** NO-GO
**Experiment:** I ran the new BACKUP-RESTORE.md block (`. deploy/scripts/site.sh` then
`AUTONOMICS_PROD_CONTEXT=$(site_value AUTONOMICS_PROD_CONTEXT)`) from the root of my worktree under `zsh -c`, since
zsh is this Mac's shell (AGENTS.md), and again under `bash -c`. I expected `production` both times. Under zsh
it printed `site setting AUTONOMICS_PROD_CONTEXT is missing or empty in .../worktrees/site.env` and left the variable
empty, because `BASH_SOURCE[0]` is unset in zsh and `SITE_ENV` resolves one level above the repo. Under bash it
printed `ctx=[production]`.

### Findings
1. The documented way to set the context fails in the user's default shell (zsh) and leaves `AUTONOMICS_PROD_CONTEXT`
   empty. The next block's `kubectl --context=""` then quietly uses whatever the current kube context is, so
   `patch cronjob`, `scale` and `delete pod` can hit the wrong cluster. In an interactive zsh, `site_value`'s `exit 2`
   (inside `$( )`) only exits the subshell, so nothing stops the run. DATA.md now points readers to this block for the
   prod port-forward too. Shown by
   `zsh -c '. deploy/scripts/site.sh; echo "[$(site_value AUTONOMICS_PROD_CONTEXT)]"'` from the repo root,
   which prints `[]`. Smallest fix, which stays shell-neutral and needs no `deploy/` edit:
   `AUTONOMICS_PROD_CONTEXT=$(bash -c '. deploy/scripts/site.sh && site_value AUTONOMICS_PROD_CONTEXT')`,
   or `sed -n 's/^AUTONOMICS_PROD_CONTEXT=//p' deploy/site.env`.
2. BACKUP-RESTORE.md "After a killed restore" now has the set-the-context paragraph and its two-line block twice in a
   row (one ends with "Set the context first…", then "From the repo root, read the context…"). This is an editing
   leftover, not a matter of wording. It is visible in `git diff 21c2067a -- docs/infra/BACKUP-RESTORE.md`. Smallest
   fix: delete one copy.

### Done-when
- Grep prints nothing outside the exclusions — met: the brief's `git grep` at f031c29 printed nothing (exit 1).
- Every changed command block says where its variable comes from — NOT met in substance: the blocks name
  `deploy/site.env` and DEPLOY.md "Site settings", but the line they point to does not set the variable in zsh
  (Finding 1), and it appears twice (Finding 2).
- `test_poc_parity.py` passes — met: `.venv/bin/python -m unittest discover -s tools/tests -p test_poc_parity.py`
  ran 41 tests, OK. The host only feeds the loopback refusal, which still asserts exit 2.
- `make check` GREEN — taken from the claim; not re-run.

### Observations
- k8s-declarative SKILL.md line 10 now ends early ("the image registry (`AUTONOMICS_REGISTRY`)") and the line after it
  is a leftover of the old wrap. Same in DATABASE-MIGRATIONS.md ("carries both folders. The Jobs"). Re-flowing would
  tidy them.
- AGENTS.md line 6 has a short line after "named in `deploy/site.env`. It".
- ROADMAP M0 exit now says "the production host of `AUTONOMICS_PROD_HOST_RULE`", but that setting is a Traefik
  expression, not a host. "the production hosts in `AUTONOMICS_PROD_HOST_RULE`" would read better.
- AGENTS.md production rule: the meaning is kept.

### Not reviewed
`make check` (taken from the claim). I ran no kubectl against any cluster: the empty-context fallthrough is standard
kubectl behaviour and I did not reproduce it on a live cluster.

## Round 2 — d401abf1 (re-check of round 1)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I re-ran the round 1 experiment against the new BACKUP-RESTORE.md line from my worktree root at
d401abf1, under zsh (`zsh -c` around the documented assignment, then echoing the variable). I expected
`production` this time. It printed `[production]`, where round 1 printed `[]`.

### Findings
none

### Done-when
- Grep prints nothing outside the exclusions — met: the brief's `git grep` at d401abf1 printed nothing (exit 1).
- Every changed command block says where its variable comes from — met: one paragraph (lines 72-74) names
  `deploy/site.env` and DEPLOY.md "Site settings". It is followed by a single block that sets the variable through
  `bash -c`, and that block works under zsh. Finding 2 is gone: `git diff f031c29..d401abf1` deletes the duplicate.
- `test_poc_parity.py` passes — met in round 1; unchanged since (the diff touches only BACKUP-RESTORE.md).
- `make check` GREEN — taken from the claim at d401abf1; not re-run.

### Observations
- The hand-back says a sentence was added explaining that the reader is a bash script and runs in bash even from
  zsh. No such sentence is in the diff or the file; the block works anyway.
- Run outside the repo root, the line prints `site setting ... is missing` on stderr and leaves the variable empty.
  The paragraph does say "from the repo root".
- Round 1's wrap and wording observations still stand.

### Not reviewed
`make check` (taken from the claim); no kubectl run against any cluster.
