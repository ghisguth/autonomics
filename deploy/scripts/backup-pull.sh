#!/usr/bin/env bash
# The behaviour behind `make backup-pull` (docs/infra/BACKUP-RESTORE.md, "Off-host copy"): copy the newest complete
# dump pair off the production host onto this machine, verify it, prune old copies. Manual only: nothing calls this on a schedule.
# Usage: [BACKUP_PULL_DIR=<abs dir>] [BACKUP_PULL_KEEP=<n>] backup-pull.sh <kube-context>
# The dumps are root-owned (mode 600), so they are read through a temporary postgres:17 pod with the backup folder
# mounted read-only. A copy is verified by size, sha256 and `pg_restore --list` before it gets its final name.
set -euo pipefail
# A dump holds every health record, data_protection_keys and garmin_auth_state: nothing is group or world readable.
umask 077

if [ -z "${1:-}" ]; then
	echo "usage: backup-pull.sh <kube-context> (env BACKUP_PULL_DIR BACKUP_PULL_KEEP)" >&2
	exit 2
fi
ctx="$1"
keep="${BACKUP_PULL_KEEP:-7}"
here="$(cd "$(dirname "$0")" && pwd)"

fail() {
	echo "FAIL  $*" >&2
	exit 1
}
refuse() {
	echo "REFUSED: $*" >&2
	exit 1
}

case "${keep}" in
'' | *[!0-9]* | 0) refuse "BACKUP_PULL_KEEP must be a whole number of at least 1 (got '${keep}')" ;;
esac

# The folder: absolute, canonical (symlinks resolved, also when it does not exist yet) and outside the repository.
raw="${BACKUP_PULL_DIR:-${HOME}/Backups/autonomics}"
case "${raw}" in
/*) ;;
*) refuse "BACKUP_PULL_DIR must be an absolute path (got '${raw}')" ;;
esac
# No "." or ".." parts (a ".." after a folder that does not exist yet would escape the canonical comparison below),
# and no ":" (it would break the docker -v mount).
case "${raw}/" in
*/./* | */../* | *//*) refuse "BACKUP_PULL_DIR must not contain '.', '..' or empty parts (got '${raw}')" ;;
esac
case "${raw}" in
*:*) refuse "BACKUP_PULL_DIR must not contain ':' (got '${raw}')" ;;
esac
existing="${raw}"
tail_path=""
while [ ! -e "${existing}" ]; do
	tail_path="/$(basename "${existing}")${tail_path}"
	existing="$(dirname "${existing}")"
done
dir="$(realpath "${existing}")${tail_path}"
repo="$(git -C "${here}" rev-parse --show-toplevel 2>/dev/null || true)"
if [ -n "${repo}" ]; then
	repo="$(realpath "${repo}")"
	case "${dir}/" in
	"${repo}/"*) refuse "${dir} is inside the repository (${repo}); a dump must never be committable" ;;
	esac
fi

# Shared-resource queue (docs/infra/RESOURCE-LOCKS.md): the pull reads production.
[[ -z ${AUT_LOCK_prod:-} ]] && exec bash "${here}/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"

pod="aut-backup-pull-$$"
stamp=""
partial=""
finished=0

k() { kubectl --context="${ctx}" "$@"; }
remote() { k -n autonomics-storage exec "${pod}" -- "$@"; }

cleanup() {
	status=$?
	trap - EXIT
	if [ "${finished}" != 1 ] && [ -n "${partial}" ]; then
		rm -rf "${partial}"
	fi
	k -n autonomics-storage delete pod "${pod}" --ignore-not-found --wait=false >/dev/null 2>&1 || true
	exit "${status}"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

# The backup folder is mounted read-only: this pod can never alter or delete a dump.
overrides='{"spec":{"volumes":[{"name":"backups","hostPath":{"path":"/data/k3s-pv/autonomics-backups","type":"Directory"}}],"containers":[{"name":"pull","image":"postgres:17","command":["sleep","1800"],"envFrom":[{"configMapRef":{"name":"postgres-backup-config"}}],"volumeMounts":[{"name":"backups","mountPath":"/backups","readOnly":true}],"resources":{"requests":{"cpu":"50m","memory":"128Mi"},"limits":{"memory":"1Gi"}}}]}}'
k -n autonomics-storage run "${pod}" --image=postgres:17 --restart=Never --overrides="${overrides}" >/dev/null
k -n autonomics-storage wait --for=condition=ready pod/"${pod}" --timeout=180s >/dev/null

databases="$(remote printenv BACKUP_DATABASES)" || fail "cannot read BACKUP_DATABASES in the pod"
[ -n "${databases}" ] || fail "BACKUP_DATABASES is empty in the pod"
listing="$(remote ls -1 /backups)" || fail "cannot list /backups"

# The newest STAMP with a published .dump for every database ("*.partial" and lone dumps never match). The match is
# exact: a glob `autonomics-*` would also take the autonomics-blobs dumps.
for candidate in $(printf '%s\n' "${listing}" | sed -n 's/^.*-\([0-9]\{8\}-[0-9]\{6\}\)\.dump$/\1/p' | sort -ru); do
	complete=1
	for database in ${databases}; do
		printf '%s\n' "${listing}" | grep -Fxq "${database}-${candidate}.dump" || complete=0
	done
	if [ "${complete}" = 1 ]; then
		stamp="${candidate}"
		break
	fi
done
[ -n "${stamp}" ] || fail "no complete dump pair (${databases}) on the host"

mkdir -p "${dir}"
chmod 700 "${dir}"
final="${dir}/${stamp}"
if [ -d "${final}" ]; then
	if [ -f "${final}/SHA256SUMS" ] && (cd "${final}" && shasum -a 256 -c SHA256SUMS >/dev/null 2>&1) &&
		[ "$(grep -c . "${final}/SHA256SUMS")" -ge "$(printf '%s\n' ${databases} | grep -c .)" ]; then
		echo "up to date ${stamp}"
		up_to_date=1
	else
		echo "local copy ${final} fails its checksums; pulling it again"
		up_to_date=0
	fi
else
	up_to_date=0
fi

if [ "${up_to_date}" = 0 ]; then
	partial="${final}.partial"
	rm -rf "${partial}"
	mkdir "${partial}"
	sums=""
	for database in ${databases}; do
		file="${database}-${stamp}.dump"
		remote_size="$(remote stat -c %s "/backups/${file}")" || fail "cannot stat ${file} on the host"
		remote_sha="$(remote sha256sum "/backups/${file}" | awk '{print $1}')" || fail "cannot hash ${file} on the host"
		remote cat "/backups/${file}" >"${partial}/${file}" || fail "copy of ${file} broke off"
		local_size="$(wc -c <"${partial}/${file}" | tr -d ' ')"
		[ "${local_size}" = "${remote_size}" ] || fail "${file}: ${local_size} bytes copied, ${remote_size} on the host"
		local_sha="$(shasum -a 256 "${partial}/${file}" | awk '{print $1}')"
		[ "${local_sha}" = "${remote_sha}" ] || fail "${file}: sha256 ${local_sha} differs from the host's ${remote_sha}"
		toc="$(docker run --rm -v "${dir}:/d:ro" postgres:17 pg_restore --list "/d/${stamp}.partial/${file}")" ||
			fail "${file}: pg_restore --list cannot read the copy"
		[ -n "${toc}" ] || fail "${file}: pg_restore --list printed nothing"
		sums="${sums}${local_sha}  ${file}
"
		echo "copied ${file} (${local_size} bytes, sha256 ${local_sha})"
	done
	printf '%s' "${sums}" >"${partial}/SHA256SUMS"
	rm -rf "${final}"
	mv "${partial}" "${final}"
	finished=1
	echo "pulled ${stamp} into ${final}"
fi

# Retention: the newest BACKUP_PULL_KEEP stamp folders stay (the one just pulled always does); older ones and stale
# *.partial folders go.
index=0
for name in $(ls -1 "${dir}" | grep -E '^[0-9]{8}-[0-9]{6}(\.partial)?$' | sort -r); do
	case "${name}" in
	*.partial)
		rm -rf "${dir:?}/${name}"
		echo "pruned ${name}"
		continue
		;;
	esac
	index=$((index + 1))
	if [ "${index}" -gt "${keep}" ] && [ "${name}" != "${stamp}" ]; then
		rm -rf "${dir:?}/${name}"
		echo "pruned ${name}"
	fi
done
