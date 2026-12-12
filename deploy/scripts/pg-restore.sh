#!/usr/bin/env bash
# Restore one `pg_dump -Fc` archive produced by the postgres-backup CronJob into a target database.
#
# This does NOT run on your workstation: `make db-restore` pipes it (via `kubectl exec -i ... bash -s`)
# into a short-lived helper pod in the autonomics-storage namespace, where /backups is the host's
# backup directory and PGHOST/PGPORT/PGUSER/PGPASSWORD come from the postgres-backup-config ConfigMap.
#
# Usage (inside the helper pod): bash -s -- <dump-file> <target-db> [allow-live]
# Exit codes: 1 and 2 refuse before anything is dropped; 3 means DROP DATABASE was reached and a step then failed.
set -euo pipefail

DUMP_NAME="${1:-}"
TARGET_DB="${2:-}"
ALLOW_LIVE="${3:-0}"

BACKUP_DIR=/backups
# Restoring over either of these replaces live data. The happy path in docs/infra/BACKUP-RESTORE.md always targets a
# scratch database instead. Adapted from LetUsCook.
LIVE_DATABASES="autonomics autonomics-blobs"

if [ -z "${DUMP_NAME}" ] || [ -z "${TARGET_DB}" ]; then
	echo "usage: pg-restore.sh <dump-file> <target-db> [allow-live]" >&2
	exit 2
fi

DUMP_PATH="${BACKUP_DIR}/${DUMP_NAME}"
if [ ! -s "${DUMP_PATH}" ]; then
	echo "FATAL: ${DUMP_PATH} does not exist or is empty. Available dumps:" >&2
	ls -lh "${BACKUP_DIR}" >&2
	exit 1
fi

for live in ${LIVE_DATABASES}; do
	if [ "${TARGET_DB}" = "${live}" ] && [ "${ALLOW_LIVE}" != "1" ]; then
		echo "REFUSING: '${TARGET_DB}' is a live database and this restore would overwrite it." >&2
		echo "Restore into a scratch database instead, or re-run with ALLOW_LIVE_RESTORE=1." >&2
		exit 1
	fi
done

# Validate the archive before anything destructive: an unreadable or empty dump must never reach DROP DATABASE.
toc="$(pg_restore --list "${DUMP_PATH}")" || {
	echo "FATAL: pg_restore --list cannot read ${DUMP_PATH}; nothing was dropped." >&2
	exit 1
}
entries="$(printf '%s\n' "${toc}" | grep -c -E '^[0-9]+;' || true)"
if [ "${entries}" -eq 0 ]; then
	echo "FATAL: ${DUMP_PATH} lists 0 entries; nothing was dropped." >&2
	exit 1
fi

if [ "${ALLOW_LIVE}" = "1" ]; then
	echo "⚠️  DESTRUCTIVE: dropping and recreating LIVE database '${TARGET_DB}'."
fi

echo "==> verifying archive ${DUMP_PATH}"
ls -lh "${DUMP_PATH}"
echo "    table of contents entries: ${entries}"

echo "==> (re)creating target database ${TARGET_DB}"
# From the DROP on, any failure exits 3: the target is empty or partial (db-restore.sh then leaves the app down).
fatal_after_drop() {
	echo "FATAL: $1 failed after the DROP; '${TARGET_DB}' is empty or partial." >&2
	exit 3
}
psql -d postgres -v ON_ERROR_STOP=1 -c "DROP DATABASE IF EXISTS \"${TARGET_DB}\" WITH (FORCE);" || fatal_after_drop "DROP DATABASE"
psql -d postgres -v ON_ERROR_STOP=1 -c "CREATE DATABASE \"${TARGET_DB}\";" || fatal_after_drop "CREATE DATABASE"

echo "==> restoring into ${TARGET_DB}"
pg_restore --no-owner --no-acl --exit-on-error --dbname="${TARGET_DB}" "${DUMP_PATH}" || fatal_after_drop "pg_restore"

echo "==> largest restored tables"
psql -d "${TARGET_DB}" -c \
	"SELECT relname, n_live_tup FROM pg_stat_user_tables ORDER BY n_live_tup DESC LIMIT 10;"

echo "==> restore complete: ${DUMP_NAME} -> ${TARGET_DB}"
