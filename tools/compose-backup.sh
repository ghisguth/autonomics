#!/usr/bin/env bash
# The behaviour behind `make compose-backup` and `make compose-restore` (docs/infra/DOCKER.md, "Backups"): dump both
# compose databases into a new owner-only folder, and restore a verified folder back into the stack.
# Usage: tools/compose-backup.sh backup | restore        (make compose-backup; make compose-restore DIR=… CONFIRM=…)
# Env:   COMPOSE_BACKUP_DIR (the backup folder, default ${HOME}/Backups/autonomics-compose), MOCK=1 (the mock overlay),
#        DIR (restore: a folder with SHA256SUMS), CONFIRM (restore: the compose project name it replaces).
# Exit:  0 done; 1 a step failed (backup: nothing published; restore: nothing dropped and the app is back);
#        2 refused or usage, nothing changed; 3 restore failed after the first DROP (the app stays down).
set -euo pipefail
# A backup holds every health record: nothing is group or world readable, and nothing is created with a loose umask.
umask 077
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "${ROOT}"

files=(-f docker-compose.yml)
[[ -n ${MOCK:-} ]] && files+=(-f docker-compose.mock.yml)
DC=(docker compose "${files[@]}")
DATABASES="autonomics autonomics-blobs"
stack="real"
[[ -n ${MOCK:-} ]] && stack="mock"

fail() {
	echo "FAIL  $*" >&2
	exit 1
}
refuse() {
	echo "REFUSED: $*" >&2
	exit 2
}

sub="${1:-}"
case "${sub}" in
backup | restore) ;;
*)
	echo "usage: tools/compose-backup.sh backup|restore (make compose-backup; make compose-restore DIR=… CONFIRM=…)" >&2
	exit 2
	;;
esac

folder=""
partial=""
staged=0
dropped=0
stopped=0
was_running=0
finished=0
current_db=""

cleanup() {
	local rc=$?
	if [[ ${sub} == backup ]]; then
		if [[ -n ${partial} && ${finished} -eq 0 ]]; then
			rm -rf "${partial}" || true
		fi
		exit "${rc}"
	fi
	[[ ${staged} -eq 1 ]] || exit "${rc}"
	"${DC[@]}" exec -T postgres rm -rf /tmp/autonomics-restore >/dev/null 2>&1 || true
	if [[ ${dropped} -eq 1 && ${rc} -ne 0 ]]; then
		echo "FAILED after DROP: ${current_db} is empty or partial and the app stays down. Fix it, then run make compose-up" >&2
		exit 3
	fi
	if [[ ${stopped} -eq 1 && ${dropped} -eq 0 && ${was_running} -eq 1 && ${rc} -ne 0 ]]; then
		"${DC[@]}" up -d --wait >/dev/null 2>&1 || true
	fi
	exit "${rc}"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

# The folder: absolute, canonical (symlinks resolved, also when it does not exist yet) and outside the repository.
check_folder() {
	local raw existing tail_path repo
	raw="${COMPOSE_BACKUP_DIR:-${HOME}/Backups/autonomics-compose}"
	case "${raw}" in
	/*) ;;
	*) refuse "COMPOSE_BACKUP_DIR must be an absolute path (got '${raw}')" ;;
	esac
	# No "." or ".." parts (a ".." after a folder that does not exist yet would escape the canonical comparison).
	case "${raw}/" in
	*/./* | */../* | *//*) refuse "COMPOSE_BACKUP_DIR must not contain '.', '..' or empty parts (got '${raw}')" ;;
	esac
	existing="${raw}"
	tail_path=""
	while [[ ! -e ${existing} ]]; do
		tail_path="/$(basename "${existing}")${tail_path}"
		existing="$(dirname "${existing}")"
	done
	folder="$(realpath "${existing}")${tail_path}"
	repo="$(git -C "${ROOT}" rev-parse --show-toplevel 2>/dev/null || true)"
	if [[ -n ${repo} ]]; then
		repo="$(realpath "${repo}")"
		case "${folder}/" in
		"${repo}/"*) refuse "${folder} is inside the repository (${repo}); a backup must never be committable" ;;
		esac
	fi
}

do_backup() {
	check_folder
	project="$("${DC[@]}" config | awk '/^name: /{print $2; exit}')"
	[[ -n ${project} ]] || fail "docker compose config printed no project name"
	if ! "${DC[@]}" ps --status running --services | grep -qx postgres; then
		refuse "the postgres service of ${project} is not running: make compose-up first"
	fi
	stamp="$(date -u +%Y%m%d-%H%M%S)"
	base="${folder}/${project}"
	[[ ! -e ${base}/${stamp} ]] || refuse "${base}/${stamp} already exists: a backup never overwrites"
	mkdir -p "${base}"
	chmod 700 "${folder}" "${base}"
	partial="${base}/${stamp}.partial"
	mkdir "${partial}"
	for db in ${DATABASES}; do
		file="${db}-${stamp}.dump"
		"${DC[@]}" exec -T postgres pg_dump -U postgres --format=custom --compress=6 --no-owner --no-acl \
			--dbname="${db}" >"${partial}/${file}" || fail "pg_dump of ${db} failed"
		[[ -s ${partial}/${file} ]] || fail "pg_dump of ${db} produced an empty dump"
		toc="$("${DC[@]}" exec -T postgres pg_restore --list <"${partial}/${file}")" ||
			fail "pg_restore --list cannot read the ${db} dump"
		entries="$(printf '%s\n' "${toc}" | grep -c -E '^[0-9]+;' || true)"
		[[ ${entries} -gt 0 ]] || fail "pg_restore --list lists 0 entries for the ${db} dump"
		sha="$(shasum -a 256 "${partial}/${file}" | awk '{print $1}')"
		printf '%s  %s\n' "${sha}" "${file}" >>"${partial}/SHA256SUMS"
	done
	printf '%s\n' "${stack}" >"${partial}/STACK"
	mv "${partial}" "${base}/${stamp}"
	finished=1
	echo "backed up ${project} into ${base}/${stamp}"
}

start_stack() {
	"${DC[@]}" run --rm migrate-schema &&
		"${DC[@]}" run --rm migrate-blobs &&
		"${DC[@]}" up -d --wait
}

do_restore() {
	if [[ -z ${DIR:-} ]]; then
		echo "usage: DIR=<folder with SHA256SUMS> CONFIRM=<project> tools/compose-backup.sh restore" >&2
		exit 2
	fi
	[[ -d ${DIR} ]] || refuse "DIR=${DIR} is not a directory"
	dir="$(realpath "${DIR}")"
	[[ -f ${dir}/SHA256SUMS ]] || refuse "${dir}/SHA256SUMS is missing; use a make compose-backup folder"
	# Exactly one dump per database, named <db>-<STAMP>.dump (a leading '*' is stripped, as in db-restore.sh).
	sums_names="$(awk '{ f = $2; sub(/^\*/, "", f); print f }' "${dir}/SHA256SUMS")"
	main_count="$(printf '%s\n' "${sums_names}" | grep -c -x -E 'autonomics-[0-9]{8}-[0-9]{6}\.dump' || true)"
	blobs_count="$(printf '%s\n' "${sums_names}" | grep -c -x -E 'autonomics-blobs-[0-9]{8}-[0-9]{6}\.dump' || true)"
	[[ ${main_count} -eq 1 ]] || refuse "${dir}/SHA256SUMS must name exactly one autonomics-<STAMP>.dump"
	[[ ${blobs_count} -eq 1 ]] || refuse "${dir}/SHA256SUMS must name exactly one autonomics-blobs-<STAMP>.dump"
	main_name="$(printf '%s\n' "${sums_names}" | grep -x -E 'autonomics-[0-9]{8}-[0-9]{6}\.dump')"
	blobs_name="$(printf '%s\n' "${sums_names}" | grep -x -E 'autonomics-blobs-[0-9]{8}-[0-9]{6}\.dump')"
	stamp="${main_name#autonomics-}"
	stamp="${stamp%.dump}"
	(cd "${dir}" && shasum -a 256 -c SHA256SUMS >/dev/null) || refuse "${dir} fails its checksums; nothing was changed"
	folder_stack="real"
	if [[ -f ${dir}/STACK ]]; then
		folder_stack="$(head -n 1 "${dir}/STACK")"
		[[ -n ${folder_stack} ]] || folder_stack="real"
	fi
	if [[ ${folder_stack} == real && -n ${MOCK:-} ]]; then
		refuse "a real backup into the mock stack: the mock stack never holds real data (run without MOCK)"
	fi
	if [[ ${folder_stack} == mock && -z ${MOCK:-} ]]; then
		refuse "a mock backup into the real stack: run with MOCK=1"
	fi
	project="$("${DC[@]}" config | awk '/^name: /{print $2; exit}')"
	[[ -n ${project} ]] || fail "docker compose config printed no project name"
	if [[ ${CONFIRM:-} != "${project}" ]]; then
		echo "plan: restore the ${folder_stack} backup ${stamp} from ${dir} into project ${project}"
		echo "plan: replaces the databases: ${DATABASES}"
		refuse "add CONFIRM=${project} to replace both databases of ${project}"
	fi
	if "${DC[@]}" ps --status running --services | grep -qx app; then
		was_running=1
	fi
	"${DC[@]}" up -d --wait postgres
	stage=/tmp/autonomics-restore
	staged=1
	for db in ${DATABASES}; do
		case "${db}" in
		autonomics) name="${main_name}" ;;
		*) name="${blobs_name}" ;;
		esac
		want="$(awk -v n="${name}" '{ f = $2; sub(/^\*/, "", f); if (f == n) { print $1; exit } }' "${dir}/SHA256SUMS")"
		"${DC[@]}" exec -T postgres sh -c 'mkdir -p -m 700 /tmp/autonomics-restore && cat > "$1"' sh "${stage}/${name}" \
			<"${dir}/${name}" || fail "staging ${name} into the container broke off"
		got="$("${DC[@]}" exec -T postgres sha256sum "${stage}/${name}" | awk '{print $1}')"
		if [[ ${got} != "${want}" ]]; then
			echo "FATAL: the staged copy of ${name} has sha256 ${got:-none}, SHA256SUMS says ${want}; nothing was restored." >&2
			exit 1
		fi
		toc="$("${DC[@]}" exec -T postgres pg_restore --list "${stage}/${name}")" || fail "pg_restore --list cannot read ${name}"
		entries="$(printf '%s\n' "${toc}" | grep -c -E '^[0-9]+;' || true)"
		[[ ${entries} -gt 0 ]] || fail "pg_restore --list lists 0 entries for ${name}"
	done
	stopped=1
	"${DC[@]}" stop scheduler app
	dropped=1
	for db in ${DATABASES}; do
		case "${db}" in
		autonomics) name="${main_name}" ;;
		*) name="${blobs_name}" ;;
		esac
		current_db="${db}"
		"${DC[@]}" exec -T postgres psql -U postgres -d postgres -v ON_ERROR_STOP=1 \
			-c "DROP DATABASE IF EXISTS \"${db}\" WITH (FORCE);" || fail "DROP DATABASE ${db} failed"
		"${DC[@]}" exec -T postgres psql -U postgres -d postgres -v ON_ERROR_STOP=1 \
			-c "CREATE DATABASE \"${db}\";" || fail "CREATE DATABASE ${db} failed"
		"${DC[@]}" exec -T postgres pg_restore -U postgres --no-owner --no-acl --exit-on-error \
			--dbname="${db}" "${stage}/${name}" || fail "pg_restore into ${db} failed"
	done
	# Both databases are restored: from here on a failure must not exit 3 (the data is complete).
	dropped=0
	if ! start_stack; then
		echo "restored, but the stack did not start: run make compose-up" >&2
		exit 1
	fi
	echo "restored ${stamp} into ${project}"
}

case "${sub}" in
backup) do_backup ;;
restore) do_restore ;;
esac
