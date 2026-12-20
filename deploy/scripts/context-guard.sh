#!/usr/bin/env bash
# Refuse to run skaffold deploy hooks against the wrong kube context (docs/infra/DEPLOY.md).
# Usage: deploy/scripts/context-guard.sh <local|prod>
set -euo pipefail
mode="${1:-}"
source "$(dirname "$0")/site.sh"
LOCAL_CONTEXT=$(site_value AUTONOMICS_LOCAL_CONTEXT)
PROD_CONTEXT=$(site_value AUTONOMICS_PROD_CONTEXT)
ctx="${SKAFFOLD_KUBE_CONTEXT:-}"
site_local="$(dirname "$0")/../site.local.env"
case "${mode}" in
local)
	if [[ ${ctx} != "${LOCAL_CONTEXT}" ]]; then
		echo "refusing: local deploy expects context '${LOCAL_CONTEXT}', got '${ctx:-<empty>}' (prod is '${PROD_CONTEXT}'); run: skaffold run --kube-context=${LOCAL_CONTEXT}" >&2
		exit 2
	fi
	;;
prod)
	if [[ ${ctx} != "${PROD_CONTEXT}" ]]; then
		echo "refusing: prod deploy expects context '${PROD_CONTEXT}', got '${ctx:-<empty>}' (local is '${LOCAL_CONTEXT}'); run: skaffold run -p prod --kube-context=${PROD_CONTEXT}" >&2
		exit 2
	fi
	if [[ ! -f ${site_local} ]]; then
		echo "refusing: prod deploy needs deploy/site.local.env (local is '${LOCAL_CONTEXT}', prod is '${PROD_CONTEXT}'); create it with cp deploy/site.env deploy/site.local.env, then run: skaffold run -p prod --kube-context=${PROD_CONTEXT}" >&2
		exit 2
	fi
	;;
*)
	echo "usage: context-guard.sh <local|prod> (local is '${LOCAL_CONTEXT}', prod is '${PROD_CONTEXT}')" >&2
	exit 2
	;;
esac
