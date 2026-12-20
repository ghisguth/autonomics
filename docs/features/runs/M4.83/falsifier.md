# M4.83 — falsifier

## Round 1 — 78e32f8b (first pass)
**CODE:** n/a (T1)
**Class:** -
**TASK:** GO
**Experiment:** I deleted the `remove` patch of `/deploy/kubectl/defaultNamespace` from the prod profile in my
worktree; I expected the new Python test and the C# pin to go red; both did (the Python test with
`['/deploy/kubectl/defaultNamespace'] != []`, the C# pin with `ops should be`), and
`skaffold diagnose -p prod,prod-local` showed `defaultNamespace: autonomics` again.
### Experiments
| # | What I changed or ran | Target | Result |
| :-- | :-- | :-- | :-- |
| E1 | Deleted the `remove` patch (skaffold-autonomics.yaml:66-67), ran the new test | fix: skaffold-autonomics.yaml:66 | caught: `Lists differ: ['/deploy/kubectl/defaultNamespace'] != []`, exit 1 |
| E2 | Same mutation, ran `--filter-method *SkaffoldProdProfilesShouldHoldOnlyTheKustomizeSwapPatches` | Done-when 3 | caught: `failed ... ops should be`, 1 failed; green again after restore |
| E3 | Deleted `namespace: observability` from the dashboard generator in kustomize/prod | Done-when 2 | caught: `[] != ['ConfigMap/grafana-dashboards-autonomics']` from the new test |
| E4 | Deleted `namespace: observability` from the generator in kustomize/prod-local only (the overlay deploy.sh uses) | Done-when 2 | caught: `GrafanaDashboardTests.test_both_overlays_generate_the_dashboard_configmap_from_the_file` KeyError 'namespace' |
| E5 | `skaffold diagnose --yaml-only` with no profile, with `-p prod`, and with `-p prod,prod-local` | Done-when 1 | caught: local keeps `defaultNamespace: autonomics` (line 31); prod and prod,prod-local show 0 matches |
| E7 | Other paths into the class (a kubectl default namespace refusing an object of another namespace): grep of `defaultNamespace` and of `namespace:` in the manifests of skaffold-migration.yaml and skaffold-mock-garmin.yaml, which keep it | bug class: deploy/skaffold-migration.yaml:23, deploy/skaffold-mock-garmin.yaml:24 | caught: every object they apply names `namespace: autonomics` (schema/blobs migration jobs, mock-garmin deployment and service) or is the cluster-scoped Namespace, so no refusal path remains |
| E6 | `kubectl kustomize` of prod and of prod-local, `kubectl --context rancher-desktop apply --dry-run=client -f` (no -n), then with `-n autonomics` | Done-when 4 | caught: 9/9 accepted with no -n, incl. `configmap/grafana-dashboards-autonomics created (dry run)`; with `-n autonomics` the exact production error |
### Findings
none
### Outside the change
none
### Done-when
- The prod profile removes `/deploy/kubectl/defaultNamespace`, the local default stays — met: E5 diagnose output.
- A test in `tools/tests/test_manifests.py` checks the rendered prod objects and the `remove` patch, red at Base on
  the profile half — met: E1 and E3 red; unmutated run `Ran 1 test ... OK`.
- `SkaffoldProdProfilesShouldHoldOnlyTheKustomizeSwapPatches` extended (ops, paths, comment) — met: E2 red under
  mutation, 1 succeeded at HEAD. The values list holds no entry for `remove` (it has no `value:`), which is correct.
- The rendered output applied with LOCAL `kubectl apply --dry-run=client -f -` and no `-n` accepts every object — met:
  E6, 9 objects accepted for both prod and prod-local.
- Falsifier experiment: drop the `remove` patch, the new test goes red — met: E1.
- `make check` then `make check-task` green; `make visual`: none — pending: check-task (no SPA or baseline change).
### Observations
The new test renders only kustomize/prod, because prod-local needs the gitignored site.local.env.
### Not reviewed
The real `skaffold deploy` to production (owner's step; never run here).
