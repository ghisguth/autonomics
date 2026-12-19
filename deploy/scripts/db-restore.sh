#!/usr/bin/env bash
# The behaviour behind `make db-restore` (docs/infra/BACKUP-RESTORE.md): list the production dumps, or restore one.
# FROM=<local .dump> (the off-host copy of BACKUP-RESTORE.md, with its SHA256SUMS beside it) is staged into the pod instead.
# Usage: DUMP=<file> | FROM=<local file> TARGET_DB=<db> ALLOW_LIVE_RESTORE=<0|1> RESTORE_OVERRIDES=<json> db-restore.sh <kube-context>
# A restore holds the prod lock, refuses while a backup Job runs and stops at the first failing step. A live restore
# (ALLOW_LIVE_RESTORE=1 into autonomics or autonomics-blobs) stops the app meanwhile (when it exists) and starts it
# again, except after a failure past DROP DATABASE (exit 3): the target is empty or partial, so the app stays down.
# The nightly backup CronJob is suspended for the whole restore (a runtime patch, manifests unchanged) and resumed on
# every exit path, unless it was already suspended before.
set -euo pipefail

usage="usage: db-restore.sh <kube-context> (env DUMP TARGET_DB ALLOW_LIVE_RESTORE RESTORE_OVERRIDES)"
if [ -z "${1:-}" ] || [ -z "${RESTORE_OVERRIDES+x}" ]; then
	echo "${usage}" >&2
	exit 2
fi
ctx="$1"
dump="${DUMP:-}"
target="${TARGET_DB:-autonomics-restore-check}"
allow_live="${ALLOW_LIVE_RESTORE:-0}"

# FROM: a local dump from the off-host copy. Everything that can be wrong is refused before any pod exists.
from="${FROM:-}"
stage=""
if [ -n "${from}" ]; then
	if [ -n "${dump}" ]; then
		echo "REFUSED: FROM and DUMP are both set; give one." >&2
		exit 2
	fi
	if [ ! -f "${from}" ] || [ ! -r "${from}" ]; then
		echo "REFUSED: FROM=${from} is not a readable file." >&2
		exit 2
	fi
	base="$(basename "${from}")"
	sums="$(dirname "${from}")/SHA256SUMS"
	want=""
	[ -f "${sums}" ] && want="$(awk -v n="${base}" '{ f = $2; sub(/^\*/, "", f); if (f == n) { print $1; exit } }' "${sums}")"
	if [ -z "${want}" ]; then
		echo "REFUSED: ${sums} is missing or has no entry for ${base}; use a copy pulled as in docs/infra/BACKUP-RESTORE.md." >&2
		exit 2
	fi
	# A name that cannot collide with the production host's own dumps (<db>-<STAMP>.dump).
	stage="restore-from-$$-${base}"
	dump="${stage}"
fi

# Shared-resource queue (docs/infra/RESOURCE-LOCKS.md): only a restore takes it, listing is read-only.
[[ -n ${dump} && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"

k() { kubectl --context="${ctx}" "$@"; }

pod="aut-pg-restore-$$"
scaled=0
staged=0
suspended=0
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
	if [ -n "${stage}" ] && [ "${staged}" = 1 ]; then
		k -n autonomics-storage exec "${pod}" -- rm -f "/backups/${stage}" "/backups/${stage}.partial" >/dev/null 2>&1 ||
			echo "WARNING: could not remove /backups/${stage} on the host; delete it by hand." >&2
	fi
	k -n autonomics-storage delete pod "${pod}" --ignore-not-found --wait=false >/dev/null 2>&1 || true
	if [ "${suspended}" = 1 ] && ! k -n autonomics-storage patch cronjob postgres-backup -p '{"spec":{"suspend":false}}' >/dev/null; then
		echo "FAILED to resume the backup CronJob. Run by hand: kubectl --context=${ctx} -n autonomics-storage patch cronjob postgres-backup -p '{\"spec\":{\"suspend\":false}}'" >&2
		[ "${status}" -eq 0 ] && status=1
	fi
	exit "${status}"
}

trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

if [ -n "${dump}" ]; then
	# Suspend first, then guard: a backup that starts in between is seen by the guard. A CronJob that was already
	# suspended stays suspended.
	if [ "$(k -n autonomics-storage get cronjob postgres-backup -o 'jsonpath={.spec.suspend}')" != true ]; then
		suspended=1
		k -n autonomics-storage patch cronjob postgres-backup -p '{"spec":{"suspend":true}}' >/dev/null
	fi
	bash "$(dirname "$0")/backup-guard.sh" "${ctx}"
fi

k -n autonomics-storage run "${pod}" --image=postgres:17 --restart=Never --overrides="${RESTORE_OVERRIDES}" >/dev/null
k -n autonomics-storage wait --for=condition=ready pod/"${pod}" --timeout=180s >/dev/null

if [ -z "${dump}" ]; then
	k -n autonomics-storage exec "${pod}" -- ls -lht /backups
	exit 0
fi

if [ -n "${stage}" ]; then
	staged=1
	k -n autonomics-storage exec -i "${pod}" -- sh -c 'cat > "$1"' sh "/backups/${stage}.partial" <"${from}"
	got="$(k -n autonomics-storage exec "${pod}" -- sha256sum "/backups/${stage}.partial" | awk '{print $1}')"
	if [ "${got}" != "${want}" ]; then
		echo "FATAL: the staged copy has sha256 ${got:-none}, SHA256SUMS says ${want}; nothing was restored." >&2
		exit 1
	fi
	k -n autonomics-storage exec "${pod}" -- mv "/backups/${stage}.partial" "/backups/${stage}"
fi

if [ "${allow_live}" = 1 ] && { [ "${target}" = autonomics ] || [ "${target}" = autonomics-blobs ]; }; then
	# After a disk loss the app is not deployed yet (`make initialize-prod` never deploys it): nothing to stop.
	if k -n autonomics get deploy/autonomics >/dev/null 2>&1; then
		scaled=1
		k -n autonomics scale deploy/autonomics --replicas=0
		if ! k -n autonomics wait --for=delete pod -l app=autonomics --timeout=120s; then
			left="$(k -n autonomics get pods -l app=autonomics -o name)"
			if [ -n "${left}" ]; then
				echo "FATAL: the app pods did not stop (${left}); nothing was restored." >&2
				exit 1
			fi
		fi
	else
		echo "deploy/autonomics does not exist in namespace autonomics; nothing to stop (deploy it after the restore)."
	fi
fi

restore_rc=0
k -n autonomics-storage exec -i "${pod}" -- bash -s -- "${dump}" "${target}" "${allow_live}" < "$(dirname "$0")/pg-restore.sh" || restore_rc=$?
if [ "${restore_rc}" -eq 3 ] && [ "${scaled}" = 1 ]; then
	# pg-restore.sh exits 3 only after DROP DATABASE ran: the target is empty or partial, so the app must not start on it.
	scaled=0
	echo "FAILED after DROP: ${target} is empty or partial and the app stays down. Fix the restore, then run by hand: kubectl --context=${ctx} -n autonomics scale deploy/autonomics --replicas=1" >&2
fi
exit "${restore_rc}"
