#!/bin/bash
# The postgres-credentials Secret (key `password`, docs/infra/SECRETS.md), one copy in each of the namespaces `autonomics`
# and `autonomics-storage`. Behind `make postgres-secret-upload[-prod]` and `make postgres-secret-update[-prod]`, and
# called by the deploy scripts before anything is built or applied.
# Usage: db-secret.sh check <kube-context> [--no-server]
#        db-secret.sh password <kube-context>        prints the value, for command substitution only
#        db-secret.sh upload generate|prompt <kube-context>
#        db-secret.sh update <kube-context>
# The value never travels in argv: it is read from stdin and written with --from-file=password=/dev/stdin.
set -euo pipefail
source "$(dirname "$0")/site.sh"
PROD_CONTEXT=$(site_value AUTONOMICS_PROD_CONTEXT)

SECRET=postgres-credentials
NAMESPACES=(autonomics autonomics-storage)
ALPHABET='^[A-Za-z0-9._~-]{8,}$'

usage="usage: db-secret.sh check <context> [--no-server] | password <context> | upload generate|prompt <context> | update <context>"
command=${1:-}
case "${command}" in
check | password | update) context=${2:-} ;;
upload)
	mode=${2:-}
	context=${3:-}
	[[ ${mode} == generate || ${mode} == prompt ]] || {
		echo "${usage}" >&2
		exit 2
	}
	;;
*)
	echo "${usage}" >&2
	exit 2
	;;
esac
[[ -n ${context} ]] || {
	echo "${usage}" >&2
	exit 2
}

suffix=""
[[ ${context} == "${PROD_CONTEXT}" ]] && suffix="-prod"
upload_target="make postgres-secret-upload${suffix}"
update_target="make postgres-secret-update${suffix}"

k() { kubectl --context="${context}" "$@"; }

# The value in one namespace, empty when the Secret or the key is missing.
read_secret() {
	k -n "$1" get secret "${SECRET}" -o go-template='{{index .data "password" | base64decode}}' 2>/dev/null || true
}

# The pod IP of a ready deploy/postgres pod, empty when there is none (nothing to test against).
server_ip() {
	k -n autonomics-storage get pods -l app=postgres -o jsonpath='{.items[?(@.status.containerStatuses[0].ready==true)].status.podIP}' 2>/dev/null || true
}

# Whether the running server opens with the value, over the pod IP: loopback is `trust` in the image's pg_hba.conf and
# proves nothing. No ready pod is "nothing to test". The value goes in through stdin, not argv.
server_accepts() {
	local ip
	ip=$(server_ip)
	[[ -n ${ip} ]] || return 0
	printf '%s\n' "$1" | k -n autonomics-storage exec -i deploy/postgres -- bash -c \
		'IFS= read -r PGPASSWORD; export PGPASSWORD; exec psql -h "$1" -U postgres -d postgres -tAc "select 1"' _ "${ip}" >/dev/null 2>&1
}

# Writes the value into both namespaces (creating them with the dry-run-apply idiom of the other secret targets).
write_secrets() {
	local ns
	for ns in "${NAMESPACES[@]}"; do
		k create namespace "${ns}" --dry-run=client -o yaml | k apply -f - >/dev/null
		printf '%s' "$1" | k -n "${ns}" create secret generic "${SECRET}" --from-file=password=/dev/stdin --dry-run=client -o yaml | k apply -f - >/dev/null
	done
	echo "✅ ${SECRET} written to ${NAMESPACES[*]} on ${context} (the value is never printed)."
}

# Reads a value silently, twice, and checks the alphabet. Sets `value`.
prompt_value() {
	local again
	IFS= read -r -s -p "Postgres password for ${context}: " value || true
	echo >&2
	IFS= read -r -s -p "Again: " again || true
	echo >&2
	if [[ ${value} != "${again}" ]]; then
		echo "❌ The two entries differ; nothing written." >&2
		exit 1
	fi
	if ! [[ ${value} =~ ${ALPHABET} ]]; then
		echo "❌ The password must be at least 8 characters from A-Z a-z 0-9 . _ ~ - (it goes into URLs); nothing written." >&2
		exit 1
	fi
}

case "${command}" in
check)
	main=$(read_secret autonomics)
	storage=$(read_secret autonomics-storage)
	if [[ -z ${main} || -z ${storage} ]]; then
		echo "❌ ${SECRET} is missing or empty in autonomics or autonomics-storage on ${context}: run ${upload_target}." >&2
		exit 1
	fi
	if [[ ${main} != "${storage}" ]]; then
		echo "❌ ${SECRET} differs between autonomics and autonomics-storage on ${context}: run ${update_target} (or ${upload_target} after deleting the odd copy)." >&2
		exit 1
	fi
	if [[ ${3:-} != --no-server ]] && ! server_accepts "${main}"; then
		echo "❌ The running Postgres on ${context} rejects the value of ${SECRET}. POSTGRES_PASSWORD only acts at initdb: set the server's password first (rotation runbook, docs/infra/SECRETS.md), then ${update_target}." >&2
		exit 1
	fi
	echo "✅ ${SECRET} is present and equal in both namespaces on ${context}."
	;;
password)
	value=$(read_secret autonomics-storage)
	if [[ -z ${value} ]]; then
		echo "❌ ${SECRET} is missing on ${context}: run ${upload_target}, or set PGPASSWORD." >&2
		exit 1
	fi
	printf '%s\n' "${value}"
	;;
upload)
	main=$(read_secret autonomics)
	storage=$(read_secret autonomics-storage)
	if [[ -n ${main} && -n ${storage} ]]; then
		echo "✅ ${SECRET} already exists on ${context}; skipping (${update_target} replaces it)."
		exit 0
	fi
	if [[ ${mode} == generate ]]; then
		if [[ ${context} == "${PROD_CONTEXT}" ]]; then
			echo "❌ A generated password is local only: production keeps its current one. Run ${upload_target} and type it." >&2
			exit 2
		fi
		value=$(openssl rand -hex 24)
		write_secrets "${value}"
		echo "Next: make initialize-storage (a fresh Postgres takes the new password; local data is lost)."
	else
		prompt_value
		if ! server_accepts "${value}"; then
			echo "❌ The running Postgres on ${context} rejects that value; nothing written. Type the password the server has now." >&2
			exit 1
		fi
		write_secrets "${value}"
	fi
	;;
update)
	# One user at a time, like migrate.sh.
	[[ ${context} == "${PROD_CONTEXT}" && -z ${AUT_LOCK_prod:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" prod run "${0##*/}" bash "$0" "$@"
	LOCAL_CONTEXT=$(site_value AUTONOMICS_LOCAL_CONTEXT)
	[[ ${context} == "${LOCAL_CONTEXT}" && -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"
	prompt_value
	# Rotation order is enforced: ALTER ROLE first (docs/infra/SECRETS.md), then the Secret. With no ready server there
	# is nothing to prove the order against, so nothing is written.
	if [[ -z $(server_ip) ]]; then
		echo "❌ No ready Postgres pod on ${context}: the new value cannot be checked against the server; nothing written. Start it (make initialize-storage${suffix}) and rotate with the runbook (docs/infra/SECRETS.md)." >&2
		exit 1
	fi
	if ! server_accepts "${value}"; then
		echo "❌ The running Postgres on ${context} rejects that value; nothing written. Change the role's password first (rotation runbook, docs/infra/SECRETS.md), then run ${update_target} again." >&2
		exit 1
	fi
	write_secrets "${value}"
	# The app keeps the old environment until it restarts; CronJobs and Jobs read the Secret at each run.
	if k -n autonomics get deploy/autonomics >/dev/null 2>&1; then
		k -n autonomics rollout restart deploy/autonomics
		k -n autonomics rollout status deploy/autonomics --timeout=300s
		echo "✅ The app restarted on the new value."
	else
		echo "ℹ️  deploy/autonomics does not exist on ${context} yet: nothing to restart."
	fi
	;;
esac
