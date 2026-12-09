#!/usr/bin/env bash
# The deployment pipeline behind `make deploy` / `make deploy-prod` (docs/infra/DEPLOY.md):
# build (app + e2e images) -> unit and component tests -> migrations -> deploy -> rollout -> in-cluster e2e.
# Usage: deploy/scripts/deploy.sh <kube-context> [prod]       Adapted from LetUsCook.
set -euo pipefail
# Shared-resource queue (docs/infra/RESOURCE-LOCKS.md): production and the local cluster take one user at a time.
[[ ${1:-} == production && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"
[[ ${1:-} == rancher-desktop && -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"

KUBE_CONTEXT="${1:?usage: deploy.sh <kube-context> [prod]}"
PROFILE_PREFIX=""
if [ "${2:-}" = "prod" ]; then
	PROFILE_PREFIX="prod,"
fi

cd "$(dirname "$0")/../.."
_BUILD_APP=$(mktemp)
_BUILD_E2E=$(mktemp)
_BUILD_JSON=$(mktemp)
_KUBECONFIG=$(mktemp)
trap 'rm -f "$_BUILD_APP" "$_BUILD_E2E" "$_BUILD_JSON" "$_KUBECONFIG"' EXIT

echo "🔨 Building the app image for [${KUBE_CONTEXT}]..."
skaffold --kube-context="${KUBE_CONTEXT}" build --cache-artifacts=false -p "${PROFILE_PREFIX}autonomics" -q > "$_BUILD_APP"
echo "🔨 Building the end-to-end test image..."
skaffold --kube-context="${KUBE_CONTEXT}" build --cache-artifacts=false -p "${PROFILE_PREFIX}verify" -q > "$_BUILD_E2E"
jq -s '.[0].builds += .[1].builds | .[0]' "$_BUILD_APP" "$_BUILD_E2E" > "$_BUILD_JSON"

echo "🧪 Running unit and component tests..."
dotnet test Autonomics.slnx -c Release -p:SkipClientApp=true

echo "🗄️  Running migrations..."
bash deploy/scripts/migrate.sh "${KUBE_CONTEXT}"

echo "🚀 Deploying to [${KUBE_CONTEXT}]..."
skaffold deploy --kube-context="${KUBE_CONTEXT}" -p "${PROFILE_PREFIX}autonomics" -a "$_BUILD_JSON"
kubectl --context="${KUBE_CONTEXT}" -n autonomics rollout status deploy/autonomics --timeout=300s

echo "🔬 Running end-to-end tests in-cluster..."
kubectl --context="${KUBE_CONTEXT}" -n autonomics delete job autonomics-e2e --ignore-not-found
kubectl config view --minify --flatten --context="${KUBE_CONTEXT}" > "$_KUBECONFIG"
KUBECONFIG="$_KUBECONFIG" skaffold verify -p "${PROFILE_PREFIX}verify" -a "$_BUILD_JSON"

echo "✅ Deployed and verified on [${KUBE_CONTEXT}]."
