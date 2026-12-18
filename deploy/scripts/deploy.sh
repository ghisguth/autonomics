#!/usr/bin/env bash
# The deployment pipeline behind `make deploy` / `make deploy-prod` (docs/infra/DEPLOY.md):
# build (app + e2e images) -> unit and component tests -> migrations -> deploy -> rollout -> in-cluster e2e.
# Usage: deploy/scripts/deploy.sh <kube-context> [prod]       Adapted from LetUsCook.
set -euo pipefail
# The registry and both contexts come from the site file (docs/infra/DEPLOY.md, "Site settings"), read before the
# guard and the lock. The artifact names are bare: skaffold prefixes them with the registry.
source "$(dirname "$0")/site.sh"
SKAFFOLD_DEFAULT_REPO=$(site_value AUTONOMICS_REGISTRY)
export SKAFFOLD_DEFAULT_REPO
PROD_CONTEXT=$(site_value AUTONOMICS_PROD_CONTEXT)
LOCAL_CONTEXT=$(site_value AUTONOMICS_LOCAL_CONTEXT)
# Production mode comes from the context; an optional second argument must agree with it (checked before the lock).
if [[ -n ${1:-} ]] && { [[ ${1} == "${PROD_CONTEXT}" && -n ${2:-} && ${2} != prod ]] || [[ ${1} != "${PROD_CONTEXT}" && ${2:-} == prod ]]; }; then
	echo "refusing: kube context '${1}' and argument '${2}' disagree about production (${PROD_CONTEXT} takes 'prod' or nothing)." >&2
	exit 2
fi
# Shared-resource queue (docs/infra/RESOURCE-LOCKS.md): production and the local cluster take one user at a time.
[[ ${1:-} == "${PROD_CONTEXT}" && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"
[[ ${1:-} == "${LOCAL_CONTEXT}" && -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"

KUBE_CONTEXT="${1:?usage: deploy.sh <kube-context> [prod]}"
# Fail closed (docs/infra/DEPLOY.md, "Site settings"): production never runs with the example values of site.env.
if [[ ${1:-} == "${PROD_CONTEXT}" && ! -f "$(dirname "$0")/../site.local.env" ]]; then
	echo "refusing: production needs deploy/site.local.env (this site's real values); deploy/site.env holds the neutral example values. Create it: cp deploy/site.env deploy/site.local.env and set the six values (docs/infra/DEPLOY.md), then run again." >&2
	exit 2
fi
PROFILE_PREFIX=""
# The local e2e gate (AUTONOMICS_E2E_LOCAL) is set by the `local` profile, only for the configured local context.
# Production builds with the prod-local overlay: its site ConfigMap merges site.env with the gitignored
# site.local.env (the guard above proved the file exists), so the manifests carry this deployment's real values.
# Only the app config takes prod-local; the verify config has no such profile, so it gets prod,verify (as e2e.sh).
VERIFY_PROFILE="verify"
if [ "${KUBE_CONTEXT}" = "${PROD_CONTEXT}" ]; then
	PROFILE_PREFIX="prod,prod-local,"
	VERIFY_PROFILE="prod,verify"
elif [ "${KUBE_CONTEXT}" = "${LOCAL_CONTEXT}" ]; then
	VERIFY_PROFILE="verify,local"
fi

# Fail fast: without the postgres-credentials Secret (equal in both namespaces, and accepted by the running server) the
# new pods could not start, so nothing is built or applied (docs/infra/SECRETS.md).
bash "$(dirname "$0")/db-secret.sh" check "${KUBE_CONTEXT}"

cd "$(dirname "$0")/../.."
# The commit the app image reports in /api/status (skaffold-autonomics.yaml passes it as the SOURCE_REVISION build arg).
AUTONOMICS_SOURCE_REVISION="$(git rev-parse HEAD)"
export AUTONOMICS_SOURCE_REVISION
_BUILD_APP=$(mktemp)
_BUILD_E2E=$(mktemp)
_BUILD_JSON=$(mktemp)
_BUILD_MOCK=$(mktemp)
_KUBECONFIG=$(mktemp)
trap 'rm -f "$_BUILD_APP" "$_BUILD_E2E" "$_BUILD_MOCK" "$_BUILD_JSON" "$_BUILD_JSON.merged" "$_KUBECONFIG"' EXIT

echo "🔨 Building the app image for [${KUBE_CONTEXT}]..."
skaffold --kube-context="${KUBE_CONTEXT}" build --cache-artifacts=false -p "${PROFILE_PREFIX}autonomics" -q > "$_BUILD_APP"
echo "🔨 Building the end-to-end test image..."
skaffold --kube-context="${KUBE_CONTEXT}" build --cache-artifacts=false -p "${VERIFY_PROFILE}" -q > "$_BUILD_E2E"
jq -s '.[0].builds += .[1].builds | .[0]' "$_BUILD_APP" "$_BUILD_E2E" > "$_BUILD_JSON"
# MockGarmin exists on the local cluster only (the stand-in the local app and CronJobs call): never built for prod.
if [ -z "$PROFILE_PREFIX" ]; then
	echo "🔨 Building the MockGarmin image..."
	skaffold --kube-context="${KUBE_CONTEXT}" build --cache-artifacts=false -p mock-garmin -q > "$_BUILD_MOCK"
	jq -s '.[0].builds += .[1].builds | .[0]' "$_BUILD_JSON" "$_BUILD_MOCK" > "$_BUILD_JSON.merged"
	mv "$_BUILD_JSON.merged" "$_BUILD_JSON"
fi

echo "🧪 Running unit and component tests..."
dotnet test Autonomics.slnx -c Release -p:SkipClientApp=true

echo "🗄️  Running migrations..."
bash deploy/scripts/migrate.sh "${KUBE_CONTEXT}"

echo "🚀 Deploying to [${KUBE_CONTEXT}]..."
skaffold deploy --kube-context="${KUBE_CONTEXT}" -p "${PROFILE_PREFIX}autonomics" -a "$_BUILD_JSON"
kubectl --context="${KUBE_CONTEXT}" -n autonomics rollout status deploy/autonomics --timeout=300s
if [ -z "$PROFILE_PREFIX" ]; then
	skaffold deploy --kube-context="${KUBE_CONTEXT}" -p mock-garmin -a "$_BUILD_JSON"
	kubectl --context="${KUBE_CONTEXT}" -n autonomics rollout status deploy/mock-garmin --timeout=300s
fi

echo "🔬 Running end-to-end tests in-cluster..."
kubectl --context="${KUBE_CONTEXT}" -n autonomics delete job autonomics-e2e --ignore-not-found
kubectl config view --minify --flatten --context="${KUBE_CONTEXT}" > "$_KUBECONFIG"
KUBECONFIG="$_KUBECONFIG" skaffold verify -p "${VERIFY_PROFILE}" -a "$_BUILD_JSON"

if [ -z "$PROFILE_PREFIX" ]; then
	echo "🔁 Proving the CronJob-triggered sync against MockGarmin..."
	bash deploy/scripts/sync-e2e.sh "${KUBE_CONTEXT}"
fi

echo "✅ Deployed and verified on [${KUBE_CONTEXT}]."
