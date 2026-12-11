#!/usr/bin/env bash
# The behaviour behind `make db-restore` (docs/infra/BACKUP-RESTORE.md): list the production dumps, or restore one.
# Usage: DUMP=<file> TARGET_DB=<db> ALLOW_LIVE_RESTORE=<0|1> RESTORE_OVERRIDES=<json> db-restore.sh <kube-context>
# A restore holds the prod lock, refuses while a backup Job runs and stops at the first failing step. A live restore
# (ALLOW_LIVE_RESTORE=1 into autonomics or autonomics-blobs) stops the app meanwhile and always starts it again.
set -euo pipefail

: "${RESTORE_OVERRIDES?usage: db-restore.sh <kube-context> (env DUMP TARGET_DB ALLOW_LIVE_RESTORE RESTORE_OVERRIDES)}"
ctx="${1:?usage: db-restore.sh <kube-context> (env DUMP TARGET_DB ALLOW_LIVE_RESTORE RESTORE_OVERRIDES)}"
dump="${DUMP:-}"
target="${TARGET_DB:-autonomics-restore-check}"
allow_live="${ALLOW_LIVE_RESTORE:-0}"

# Shared-resource queue (docs/infra/RESOURCE-LOCKS.md): only a restore takes it, listing is read-only.
[[ -n ${dump} && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"

k() { kubectl --context="${ctx}" "$@"; }

pod="aut-pg-restore-$$"
scaled=0
status=0

cleanup() {
	status=$?
	trap - EXIT
	if [ "${scaled}" = 1 ]; then
		if ! { k -n autonomics scale deploy/autonomics --replicas=1 && k -n autonomics rollout status deploy/autonomics --timeout=300s; }; then
			echo "FAILED to start the app again. Run by hand: kubectl --context=${ctx} -n autonomics scale deploy/autonomics --replicas=1" >&2
			[ "${status}" -eq 0 ] && status=1
		fi
	fi
	k -n autonomics-storage delete pod "${pod}" --ignore-not-found --wait=false >/dev/null 2>&1 || true
	exit "${status}"
}

if [ -n "${dump}" ]; then
	bash "$(dirname "$0")/backup-guard.sh" "${ctx}"
fi

trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

k -n autonomics-storage run "${pod}" --image=postgres:17 --restart=Never --overrides="${RESTORE_OVERRIDES}" >/dev/null
k -n autonomics-storage wait --for=condition=ready pod/"${pod}" --timeout=180s >/dev/null

if [ -z "${dump}" ]; then
	k -n autonomics-storage exec "${pod}" -- ls -lht /backups
	exit 0
fi

if [ "${allow_live}" = 1 ] && { [ "${target}" = autonomics ] || [ "${target}" = autonomics-blobs ]; }; then
	scaled=1
	k -n autonomics scale deploy/autonomics --replicas=0
	if ! k -n autonomics wait --for=delete pod -l app=autonomics --timeout=120s; then
		left="$(k -n autonomics get pods -l app=autonomics -o name)"
		if [ -n "${left}" ]; then
			echo "FATAL: the app pods did not stop (${left}); nothing was restored." >&2
			exit 1
		fi
	fi
fi

k -n autonomics-storage exec -i "${pod}" -- bash -s -- "${dump}" "${target}" "${allow_live}" < "$(dirname "$0")/pg-restore.sh"
