# M0.14 — falsifier

## Round 1 — 32668c4 (first pass)
**CODE:** NO-GO
**Class:** work
**TASK:** NO-GO
**Experiment:** In worktree `/tmp/autonomics/Autonomics/worktrees/falsify` at 32668c4 I ran
`tools/tests/test_manifests.py` against 7 mutations. Five went red as expected: dropping `cpu` from the LimitRange
`default`, removing the app's `limits.memory`, setting a sync deadline to 900, removing limit-range from `rawYaml`, and
a Postgres prod request of 2Gi (above its 1Gi limit). Two stayed **green** that should have gone red. (a) Moving
`limit-range.yaml` to rawYaml index 2, which makes the prod patches replace the LimitRange with deployment-prod, keep
deployment-local, and replace the Service with the IngressRoute. (b) Adding `cpu: "1"` to the app's limits. Then I
checked the live cluster to see what the LimitRange does. It injects a 1-CPU limit into every container in
`autonomics`, including the app.

### Findings
1. (work) The LimitRange `default.cpu: "1"` puts a CPU limit on every container in namespace `autonomics` that sets
   none. That covers the app, the dbmate Jobs, the sync triggers and the e2e pod. The brief says "no CPU limits, as in
   the backup CronJob", and the claim does not mention this change. Live:
   ```
   kubectl --context rancher-desktop -n autonomics get pods -o 'custom-columns=NAME:.metadata.name,RES:.spec.containers[*].resources'
   ```
   shows `autonomics-… limits:map[cpu:1 memory:1Gi]`.
   `kubectl … exec deploy/autonomics -- sh -c 'cat /sys/fs/cgroup/cpu.max; nproc'`
   prints `100000 100000` / `1`, so the app is quota'd to 1 core and .NET sees ProcessorCount=1. Postgres has no
   LimitRange and prints `max 100000` / `6`. A reprocess on the app is now throttled to one core, and .NET sizes its
   thread pool and GC from that single core. The same would happen in production on prodserver.Home. The test also *requires*
   this: `for key in ("cpu", "memory"): self.assertIn(key, item["default"])`. — smallest fix: drop `cpu` from the
   LimitRange `default` (keep `memory: 1Gi`; keep `defaultRequest` cpu and memory). In the test, assert that `cpu` is
   **not** in `default`, and that no container in the manifests has `limits.cpu`.
2. (tests) Nothing guards the claim that the LimitRange is listed last so the prod patches stay valid. Mutation (a)
   stays green, and that layout would deploy deployment-local and drop the Service in prod. — smallest fix: in the
   test, assert `rawYaml[2]` ends in `deployment-local.yaml` and `rawYaml[4]` in `ingressroute-local.yaml`, so the
   indices of the prod profile's `replace` patches point at their local counterparts. A tighter version: apply each
   patch and assert the result lists only `-prod` files at those indices.

### Done-when
- No BestEffort after deploy and sync-run — met: live `-n autonomics` shows the app, both migrations and
  `sync-run-manual-h6m7k` as Burstable. The only BestEffort row is `garmin-sync-day-29946660-2zhpx`, an old completed
  pod with empty resources from before the change. `-n autonomics-storage`: Postgres is Burstable. I did not see the
  e2e pod myself; that rests on the implementer's watch.
- activeDeadlineSeconds > 900 — met: both live CronJobs return `1200`.
- e2e green with resources — met per the amendment (the LimitRange replaces the override; e2e 3/3 in R/e2e.log as
  claimed). But the resources it gets include the CPU limit from finding 1.
- Restore pod dry run — met: `kubectl run … --overrides="$RESTORE_OVERRIDES" --dry-run=client -o yaml` against
  rancher-desktop shows the full container (image, command, envFrom, volumeMounts) plus requests 50m/128Mi and limit
  memory 1Gi.
- Red first — met: R/red.log shows 3 failures and 1 error at BASE, and HEAD is OK. The test file now carries the
  wrong CPU assertion (finding 1).
- Report numbers — not reviewed (`docs/features/reports/M0.14.md` is not written yet).
- check / check-task / check-batch — not mine to run.
- Scope: the brief said "no CPU limits" and "stop and report rather than adding a LimitRange unasked". The user's
  option 3 allows the LimitRange, but not the CPU limit it brings in. That is why TASK is NO-GO.

### Observations
- The e2e pod gets 50m/128Mi from `defaultRequest`, below the brief's 100m/256Mi starting value. That is acceptable
  with the amendment, but say so in the report.
- The `DEPLOY.md` row says "limit 1 CPU / 1Gi"; update it with fix 1.
- Unrelated brief edits for M0.3, M0.15 and M0.16 are in `git diff cf8e7d5`. They are workflow files, not M0.14 scope.

### Not reviewed
The report (not written yet), live e2e pod resources (not observed directly), and the per-file undo-to-BASE claim (the
mutations above cover the same ground).

## Round 2 — c248cc9 (re-check of round 1)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree at c248cc9 I re-applied both mutations that stayed green in round 1, plus two
new ones. (a) `limit-range.yaml` moved to rawYaml index 2: now red. (b) `cpu: "1"` added to the app's limits in
deployment-prod: now red (`test_no_container_sets_a_cpu_limit`). (c) `cpu: "1"` put back in the LimitRange `default`:
red. (d) service and ingressroute-local swapped in rawYaml: red. The unmutated test is OK. Live on rancher-desktop:
the LimitRange is `default {memory 1Gi}`, `defaultRequest {cpu 50m, memory 128Mi}`. The app pod has
`limits {memory 1Gi}`, and inside it `cpu.max` is `max 100000` and `nproc` is 6. Finding 1 is fixed.

### Findings
none

### Done-when
- No BestEffort — met as in round 1: the app is Burstable with no CPU limit. The only BestEffort row is the old
  completed `garmin-sync-day-29946660-2zhpx`, created at 07:00:00Z, before the change.
- activeDeadlineSeconds, restore dry run, red first — unchanged since round 1, met.
- e2e resources — now default request 50m / 128Mi and a 1Gi memory limit, with no CPU limit (matches DEPLOY.md).

### Observations
- The live `schema-migration-n7z6q` and `blobs-migration-6ffrq` pods still show `limits.cpu: 1`. They were created at
  07:20:05Z, and the LimitRange was applied at 07:20:09Z, because migrations run before the app manifests. LimitRange
  defaults apply when a pod is admitted, so they got the old CPU default. The same goes for `sync-run-manual-h6m7k`
  (07:17:01Z). Pods created from now on are clean. If the report quotes `kubectl get pods`, it should mention this.
- Round 1 lines 20-21 rewrapped to 120 columns at the implementer's request (formatting only, wording unchanged).
- The `rawYaml` index test only checks the local entries at 2 and 4. It does not check that the prod patch targets
  match, which is sufficient for this layout.

### Not reviewed
The report (`docs/features/reports/M0.14.md`) and the e2e pod's live resources after this redeploy.

## Round 3 — 8e57a33 (re-check of round 2)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** In the falsify worktree at 8e57a33 I ran `python -m unittest test_manifests`: `Ran 6 tests`, OK. Then
I put `cpu: "1"` back in the LimitRange `default`: `FAILED (failures=1)`, so the tests still catch it after the
comment-only change. In `git diff c248cc9..8e57a33 -- tools deploy Makefile` the only code change is two
`# passes-at-base:` comments in `tools/tests/test_manifests.py`. Both name a real regression guard that passes at
BASE.

### Findings
none

### Done-when
Unchanged since round 2: met.

### Observations
- Round 1's split code span is now a fenced block, edited by the implementer. Its command line is 133 columns, which
  is fine as long as the markdown width check skips fenced code.
- The same diff range also carries unrelated brief edits (M0.5, M0.6, M0.16, M1.12). They are workflow files, outside
  M0.14.

### Not reviewed
The report (`docs/features/reports/M0.14.md`).
