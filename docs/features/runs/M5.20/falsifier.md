# M5.20 — falsifier

## Round 1 — 075c8454 (first pass)
**CODE:** GO
**Class:** -
**TASK:** GO
**Experiment:** Seven mutations, each undone alone in
`/private/tmp/autonomics/Autonomics/worktrees/falsify-M5.20`, one test class re-run after each.
(1) dropped `| .metadata.name = "tls"` from the jq filter → `test_prod_tls_copy_takes_its_source_from_the_site`
red; (2) deleted the `AUTONOMICS_PROD_TLS_NAMESPACE` guard line → `test_prod_tls_copy_stops_without_its_site_keys`
red (the SECRET guard fired instead, and the namespace-only case exited 0); (3)+(4) deleted both
`get crd ingressroutes.traefik.io` lines → `test_infra_check_reports_missing_crds` and
`test_infra_check_prod_reports_missing_prerequisites` red (`2 != 0`), the other three InfraCheckTests still
green; (5) removed the fake kubectl's `[ -n "${FAIL_ON:-}" ] &&` guard → both subTests of
`test_both_checks_pass_when_everything_is_present` red (exit 2: the empty pattern matched every call) while
the other three InfraCheckTests stayed green, so the Amendment's guard is load-bearing; (6) reverted the
`ingressroute-prod.yaml` comment to name `default` → `SiteNamesTests` red; (7) deleted the two keys from
`deploy/site.env` → `SiteSettingsTests` red and `SiteNamesTests` KeyError, the red-at-Base shape the claim
reports. I expected every mutation to go red on exactly the tests that pin it and nothing else; it did.
### Findings
none
### Done-when
- `Makefile` contains neither `LetUsCook` nor `default` — met: `grep -c` prints 0 and 0.
- `deploy/site.env` ends with the two keys — met: `tail -3` prints the comment,
  `AUTONOMICS_PROD_TLS_NAMESPACE=default` and `AUTONOMICS_PROD_TLS_SECRET=tls`.
- Byte-identical proof for the owner — met (re-run here): `make -n prod-tls-copy infra-check infra-check-prod`
  captured at Base and HEAD in the worktree, `diff` shows only the jq line, the echo line, the changed
  infra-check texts and the two added CRD lines, and the `get secret` line is byte-identical. The fake secret
  through the old filter and through the new filter: `cmp` silent. `kubectl kustomize deploy/kustomize/prod`
  with an empty `KUBECONFIG` at Base and HEAD: `cmp` identical, `grep -c AUTONOMICS_` on the render is 0.
  The report that must carry these outputs is written after `make check-task` (arg-implement GOALS), so it is
  not in `R` yet.
- New tests fail at Base and pass after — met: mutations 1, 2, 3, 4, 6 and 7 above are the per-hunk red proof;
  125 tests OK at HEAD.
- `.venv/bin/python -m unittest discover -s tools/tests -p test_manifests.py` green — met: re-ran in the
  worktree, `Ran 125 tests … OK`.
- `make test-py` — met: re-ran in the main checkout, `Ran 655 tests … OK` (2m15s).
- `make check` then `make check-task` green — not re-run here (`make check` is the implementer's gate,
  `make check-task` runs after this pass); the claim states GREEN at HEAD before each of the three commits.
### Observations
- `deploy/site.example.env`'s two new comment rows do not line up with the existing comment column (the keys
  are longer); the brief prescribes these exact rows, so this is cosmetic.
- `InfraCheckTests.test_both_checks_pass_when_everything_is_present` passes at Base by design (the Amendment
  asks for it) and carries a well-formed `# passes-at-base:` waiver, which `tools/check.py:2094` accepts.
- `.claude/skills/k8s-declarative/SKILL.md:11` still calls the shared infrastructure "installed by LetUsCook's
  make targets"; outside the brief's Touch list, so not a defect of this task.
### Not reviewed
`make check` and `make check-task` (the implementer's gate); the C# projects (the diff does not touch them).
