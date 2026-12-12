#!/usr/bin/env bash
# Run only the in-cluster end-to-end tests (skaffold verify) against the current deployment.
# Usage: deploy/scripts/e2e.sh <kube-context> [prod]        (make e2e, make e2e-prod)
set -euo pipefail
# The registry comes from the site file: the artifact names are bare, skaffold prefixes them (docs/infra/DEPLOY.md).
source "$(dirname "$0")/site.sh"
SKAFFOLD_DEFAULT_REPO=$(site_value AUTONOMICS_REGISTRY)
export SKAFFOLD_DEFAULT_REPO
# Production mode comes from the context; an optional second argument must agree with it (checked before the lock).
if [[ -n ${1:-} ]] && { [[ ${1} == production && -n ${2:-} && ${2} != prod ]] || [[ ${1} != production && ${2:-} == prod ]]; }; then
	echo "refusing: kube context '${1}' and argument '${2}' disagree about production (production takes 'prod' or nothing)." >&2
	exit 2
fi
[[ ${1:-} == production && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"
[[ ${1:-} == rancher-desktop && -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"

KUBE_CONTEXT="${1:?usage: e2e.sh <kube-context> [prod]}"
PROFILE_PREFIX=""
if [ "${KUBE_CONTEXT}" = "production" ]; then
	PROFILE_PREFIX="prod,"
fi

cd "$(dirname "$0")/../.."
_BUILD_JSON=$(mktemp)
_KUBECONFIG=$(mktemp)
trap 'rm -f "$_BUILD_JSON" "$_KUBECONFIG"' EXIT

echo "🔨 Building the end-to-end test image for [${KUBE_CONTEXT}]..."
skaffold --kube-context="${KUBE_CONTEXT}" build -p "${PROFILE_PREFIX}verify" -q > "$_BUILD_JSON"
echo "🔬 Running end-to-end tests in-cluster on [${KUBE_CONTEXT}]..."
kubectl --context="${KUBE_CONTEXT}" -n autonomics delete job autonomics-e2e --ignore-not-found
kubectl config view --minify --flatten --context="${KUBE_CONTEXT}" > "$_KUBECONFIG"
KUBECONFIG="$_KUBECONFIG" skaffold verify -p "${PROFILE_PREFIX}verify" -a "$_BUILD_JSON"
if [ -z "$PROFILE_PREFIX" ]; then
	echo "🔁 Proving the CronJob-triggered sync against MockGarmin..."
	bash deploy/scripts/sync-e2e.sh "${KUBE_CONTEXT}"
fi
