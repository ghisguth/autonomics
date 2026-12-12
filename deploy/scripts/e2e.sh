#!/usr/bin/env bash
# Run only the in-cluster end-to-end tests (skaffold verify) against the current deployment.
# Usage: deploy/scripts/e2e.sh <kube-context> [prod]        (make e2e, make e2e-prod)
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
[[ ${1:-} == "${PROD_CONTEXT}" && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"
[[ ${1:-} == "${LOCAL_CONTEXT}" && -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"

KUBE_CONTEXT="${1:?usage: e2e.sh <kube-context> [prod]}"
PROFILE_PREFIX=""
# The local e2e gate (AUTONOMICS_E2E_LOCAL) is set by the `local` profile, only for the configured local context.
VERIFY_PROFILE="verify"
if [ "${KUBE_CONTEXT}" = "${PROD_CONTEXT}" ]; then
	PROFILE_PREFIX="prod,"
	VERIFY_PROFILE="prod,verify"
elif [ "${KUBE_CONTEXT}" = "${LOCAL_CONTEXT}" ]; then
	VERIFY_PROFILE="verify,local"
fi

cd "$(dirname "$0")/../.."
_BUILD_JSON=$(mktemp)
_KUBECONFIG=$(mktemp)
trap 'rm -f "$_BUILD_JSON" "$_KUBECONFIG"' EXIT

echo "🔨 Building the end-to-end test image for [${KUBE_CONTEXT}]..."
skaffold --kube-context="${KUBE_CONTEXT}" build -p "${VERIFY_PROFILE}" -q > "$_BUILD_JSON"
echo "🔬 Running end-to-end tests in-cluster on [${KUBE_CONTEXT}]..."
kubectl --context="${KUBE_CONTEXT}" -n autonomics delete job autonomics-e2e --ignore-not-found
kubectl config view --minify --flatten --context="${KUBE_CONTEXT}" > "$_KUBECONFIG"
KUBECONFIG="$_KUBECONFIG" skaffold verify -p "${VERIFY_PROFILE}" -a "$_BUILD_JSON"
if [ -z "$PROFILE_PREFIX" ]; then
	echo "🔁 Proving the CronJob-triggered sync against MockGarmin..."
	bash deploy/scripts/sync-e2e.sh "${KUBE_CONTEXT}"
fi
