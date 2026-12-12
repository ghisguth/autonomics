#!/usr/bin/env bash
# Run the dbmate migrations (main + blob databases) as Kubernetes Jobs on one kube context.
# Usage: deploy/scripts/migrate.sh <kube-context>     (make migrate, make migrate-prod)
# The Jobs are deleted first so dbmate really re-runs (re-applying a Complete Job is a no-op); `dbmate up` is
# idempotent, so this only ever applies pending migrations. Adapted from LetUsCook.
set -euo pipefail
# The registry and both contexts come from the site file (docs/infra/DEPLOY.md, "Site settings"), read before the lock.
source "$(dirname "$0")/site.sh"
SKAFFOLD_DEFAULT_REPO=$(site_value AUTONOMICS_REGISTRY)
export SKAFFOLD_DEFAULT_REPO
PROD_CONTEXT=$(site_value AUTONOMICS_PROD_CONTEXT)
LOCAL_CONTEXT=$(site_value AUTONOMICS_LOCAL_CONTEXT)
# Shared-resource queue (docs/infra/RESOURCE-LOCKS.md): production and the local cluster take one user at a time.
[[ ${1:-} == "${PROD_CONTEXT}" && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"
[[ ${1:-} == "${LOCAL_CONTEXT}" && -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"

KUBE_CONTEXT="${1:?usage: migrate.sh <kube-context>}"
PROFILE="migration"
if [ "${KUBE_CONTEXT}" = "${PROD_CONTEXT}" ]; then
	PROFILE="prod,migration"
fi

# The Jobs read the password from the postgres-credentials Secret: check it before deleting anything.
bash "$(dirname "$0")/db-secret.sh" check "${KUBE_CONTEXT}"

cd "$(dirname "$0")/../.."
echo "🗄️  Running migrations on [${KUBE_CONTEXT}]..."
kubectl --context="${KUBE_CONTEXT}" -n autonomics delete job schema-migration blobs-migration --ignore-not-found
skaffold run --profile "${PROFILE}" --kube-context="${KUBE_CONTEXT}"
echo "⏳ Waiting for the migration Jobs..."
kubectl --context="${KUBE_CONTEXT}" -n autonomics wait --for=condition=complete --timeout=180s job/schema-migration job/blobs-migration
echo "✅ Migrations applied."
