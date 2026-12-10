#!/usr/bin/env bash
# Refuses (exit 1) while a backup Job is running in autonomics-storage. concurrencyPolicy Forbid does not
# cover the Job `make db-backup` creates by hand, and a second run must never race the nightly dump.
# Read-only: one `kubectl get jobs`. Usage: backup-guard.sh <kube-context>
set -euo pipefail

context="${1:?usage: backup-guard.sh <kube-context>}"
jobs="$(kubectl --context="${context}" -n autonomics-storage get jobs \
	-o 'jsonpath={range .items[*]}{.metadata.name}{" "}{.status.active}{"\n"}{end}')"
active="$(printf '%s\n' "${jobs}" | awk '$1 ~ /^postgres-backup/ && $2 + 0 > 0 { print $1 }')"
if [ -n "${active}" ]; then
	echo "REFUSED: a backup Job is still running (${active}). Wait for it to finish; see docs/infra/BACKUP-RESTORE.md." >&2
	exit 1
fi
