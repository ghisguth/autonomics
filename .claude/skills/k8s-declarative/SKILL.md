---
name: k8s-declarative
description: Use for anything under deploy/ or touching a cluster (the local and the production kube contexts). Enforces Infrastructure-as-Code — strictly no manual or ad-hoc kubectl apply/edit/create changes — and the Autonomics namespace, image and lock conventions. Adapted from LetUsCook.
---

# Kubernetes Declarative Management

Clusters: `rancher-desktop` (local) and the production context `AUTONOMICS_PROD_CONTEXT` (`deploy/site.env`).
Autonomics owns two namespaces, `autonomics` (app, CronJobs) and `autonomics-storage` (Postgres, backups). Traefik
with its CRDs (as Rancher Desktop and k3s ship it), the image registry (`AUTONOMICS_REGISTRY`) and the OTLP endpoints
are prerequisites of the cluster, not part of this repo: `make infra-check` and `make infra-check-prod` check them
read-only, and Autonomics never edits them.

1. **NEVER** change cluster state with a hand-typed `kubectl apply`, `kubectl edit`, `kubectl create`, `kubectl patch`
   or `kubectl delete`. The make targets and `deploy/scripts/*.sh` are the only writers.
2. **ALL** cluster state is declarative and committed under `deploy/manifests/` (`autonomics/`, `storage/`), listed in
   a skaffold config (`deploy/skaffold-*.yaml`, a `prod` profile per file activated by the kube-context) so the
   standard targets deploy it.
3. A new resource (ConfigMap, CronJob, IngressRoute, ...) means: a YAML file in the right folder, registered in the
   matching skaffold config, deployed through `make deploy` / `make deploy-prod` (or the narrower `make migrate`,
   `make initialize-storage`).
4. **NO AD-HOC FIXES**: even while troubleshooting, persist the fix into the manifests first and run it through the
   pipeline. Read-only commands (`kubectl get/describe/logs`, `kubectl create job --from=cronjob/...` through a make
   target) are fine.
5. **Secrets are never in git**: they are created by `make *-secret-upload[-prod]` targets that prompt or generate the
   value (`api-token-secret`, `garmin-identity`). The Garmin password is never stored anywhere.
6. **Production needs the user's go-ahead in this session**: `make deploy-prod`, `make migrate-prod`,
   `make initialize-prod`, `make db-restore` against production. `make deploy-prod` also refuses unless
   `make check-batch` passed at HEAD.
7. Cluster-wide work goes through the queue locks (`tools/resource-lock.sh`, `local-cluster` / `prod`); the make
   targets already take them. Never break a lock held by a live process.
8. Images are `autonomics`, `autonomics-migration`, `autonomics-e2e` in the `AUTONOMICS_REGISTRY` registry; local builds
   load into Rancher Desktop's docker, prod builds are `linux/amd64` and pushed to it. The site settings are listed in
   `docs/infra/DEPLOY.md`, "Site settings".
