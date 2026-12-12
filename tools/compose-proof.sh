#!/usr/bin/env bash
# The compose stack's proof against MockGarmin (docs/infra/DOCKER.md). Never the real Garmin API: it runs the mock overlay
# in its own project (autonomics-proof) on its own ports, and a trap always removes that project's containers, network
# and volume. The user's `autonomics` project and its volume are never named.
# Usage: tools/compose-proof.sh     (make compose-proof)
# Env:   COMPOSE_PROOF_STEP (poll step seconds, default 2), COMPOSE_PROOF_DEADLINE (seconds each wait may take, default 300).
# Exit:  0 proven, 1 a step failed, 2 docker, jq or curl is missing.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
for tool in docker jq curl; do
	if ! command -v "${tool}" >/dev/null 2>&1; then
		echo "compose-proof.sh needs ${tool} on the PATH" >&2
		exit 2
	fi
done
# The proof shares the Rancher Desktop docker daemon with the k3s deploys: queue behind them.
[[ -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "${ROOT}/tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"

STEP="${COMPOSE_PROOF_STEP:-2}"
DEADLINE="${COMPOSE_PROOF_DEADLINE:-300}"
HTTP_PORT=18080
PG_PORT=15442
ZONE=America/Los_Angeles
BASE="http://localhost:${HTTP_PORT}/autonomics"
WORK="$(mktemp -d)"
ENV_FILE="${WORK}/proof.env"
random_hex() { od -An -N24 -tx1 /dev/urandom | tr -d ' \n'; }
TOKEN="$(random_hex)"
{
	echo "POSTGRES_PASSWORD=$(random_hex)"
	echo "AUTONOMICS_API_TOKEN=${TOKEN}"
	echo "AUTONOMICS_TIME_ZONE=${ZONE}"
	echo "GARMIN_EMAIL="
	echo "AUTONOMICS_HTTP_PORT=${HTTP_PORT}"
	echo "POSTGRES_HOST_PORT=${PG_PORT}"
} >"${ENV_FILE}"
cd "${ROOT}"
BASE_FILES=(-f docker-compose.yml)
ALL_FILES=(-f docker-compose.yml -f docker-compose.mock.yml)
DC=(docker compose -p autonomics-proof --env-file "${ENV_FILE}")

cleanup() {
	local code=$?
	trap - EXIT
	"${DC[@]}" "${ALL_FILES[@]}" down -v --remove-orphans >/dev/null 2>&1 || true
	[[ -n ${WORK:-} && -d ${WORK} ]] && rm -r -- "${WORK}"
	exit "${code}"
}
trap cleanup EXIT

fail() {
	echo "FAIL  $*" >&2
	exit 1
}

runs() {
	curl -s --max-time 20 "${BASE}/api/sync/runs?limit=10" || true
}

# Waits until the jq filter (reading the last 10 runs) prints true, or the deadline passes.
wait_for() {
	local what=$1 filter=$2 waited=0 body
	while true; do
		body=$(runs)
		if [[ $(jq -r "${filter}" <<<"${body}" 2>/dev/null || true) == true ]]; then
			return 0
		fi
		if ((waited >= DEADLINE)); then
			fail "timed out after ${DEADLINE}s waiting for ${what}"
		fi
		sleep "${STEP}"
		waited=$((waited + STEP))
	done
}

echo "1/7 checking the compose files resolve (base, and base plus the mock overlay)..."
"${DC[@]}" "${BASE_FILES[@]}" config --quiet || fail "docker compose config failed for the base file"
"${DC[@]}" "${ALL_FILES[@]}" config --quiet || fail "docker compose config failed with the overlay"

echo "2/7 building and starting the mock stack (project autonomics-proof, ports ${HTTP_PORT} and ${PG_PORT})..."
"${DC[@]}" "${ALL_FILES[@]}" up -d --build --wait || fail "docker compose up --wait failed"

echo "3/7 asking readyz and /api/status..."
ready=$(curl -s -o /dev/null -w '%{http_code}' --max-time 15 "${BASE}/readyz" || true)
[[ ${ready} == 200 ]] || fail "readyz answered '${ready}', expected 200"
zone=$(curl -s --max-time 15 "${BASE}/api/status" | jq -r '.timeZone // empty' || true)
[[ ${zone} == "${ZONE}" ]] || fail "/api/status timeZone is '${zone}', expected ${ZONE}"

echo "4/7 checking the scheduler runs in ${ZONE}..."
abbreviation=$("${DC[@]}" "${ALL_FILES[@]}" exec -T scheduler date +%Z)
[[ ${abbreviation} == PST || ${abbreviation} == PDT ]] || fail "scheduler date +%Z printed '${abbreviation}', expected PST or PDT"

echo "5/7 logging in against the mock..."
login_status=""
for attempt in 1 2 3 4 5; do
	login=$(curl -s --max-time 15 -X POST -H 'Content-Type: application/json' -d '{"password":"mock-password"}' "${BASE}/api/auth/garmin/login" || true)
	login_status=$(jq -r '.status // empty' <<<"${login}" 2>/dev/null || true)
	[[ ${login_status} == connected ]] && break
	((attempt < 5)) && sleep "${STEP}"
done
[[ ${login_status} == connected ]] || fail "login answered '${login_status:-nothing}', expected connected"
wait_for "the catch-up sync to finish" 'all(.[]; .status != "running")'

echo "6/7 triggering the sync the way the schedule does..."
denied=$(curl -s -o /dev/null -w '%{http_code}' --max-time 15 -X POST "${BASE}/api/internal/sync/garmin" || true)
[[ ${denied} == 401 ]] || fail "the internal route without the token answered '${denied}', expected 401"
joblog=$("${DC[@]}" "${ALL_FILES[@]}" exec -T scheduler /usr/local/bin/trigger-sync 2>&1) || {
	echo "${joblog}" >&2
	fail "trigger-sync failed"
}
echo "${joblog}"
first=$(head -n 1 <<<"${joblog}")
trigger_status=$(jq -r '.status // empty' <<<"${first}" 2>/dev/null || true)
trigger_kind=$(jq -r '.trigger // empty' <<<"${first}" 2>/dev/null || true)
run_id=$(jq -r '.id // empty' <<<"${first}" 2>/dev/null || true)
if [[ ${trigger_status} != running || ${trigger_kind} != schedule || -z ${run_id} ]]; then
	fail "the trigger did not start a scheduled run (status '${trigger_status}', trigger '${trigger_kind}')"
fi
wait_for "run ${run_id} to leave running" "any(.[]; .id == ${run_id} and .status != \"running\")"
final=$(runs)
status=$(jq -r ".[] | select(.id == ${run_id}) | .status" <<<"${final}")
daily=$(jq -r ".[] | select(.id == ${run_id}) | .dailyUpserts" <<<"${final}")
activities=$(jq -r ".[] | select(.id == ${run_id}) | .activitiesAdded" <<<"${final}")
[[ ${status} == succeeded ]] || fail "sync run ${run_id} ended '${status}', expected succeeded: $(jq -c ".[] | select(.id == ${run_id})" <<<"${final}")"
echo "ok    sync run ${run_id} succeeded (${daily} daily, ${activities} activities)"

echo "7/7 letting crond fire an every-minute crontab (proves crond, TZ and the token reach the job)..."
newest=$(jq -r 'map(.id) | max' <<<"${final}")
"${DC[@]}" "${ALL_FILES[@]}" run -d --no-deps --name autonomics-proof-crond scheduler sh -c \
	'echo "* * * * * /usr/local/bin/trigger-sync >/proc/1/fd/1 2>/proc/1/fd/2" >/etc/crontabs/root && exec crond -f -l 8' >/dev/null
DEADLINE=90 wait_for "a new scheduled run from crond within 90 s" "any(.[]; .id > ${newest} and .trigger == \"schedule\")"
cron_run=$(runs | jq -c "[.[] | select(.id > ${newest} and .trigger == \"schedule\")] | first")
echo "ok    crond started run: ${cron_run}"
echo "compose proof OK"
