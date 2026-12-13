#!/usr/bin/env bash
# The CronJob-triggered sync proof against the in-cluster MockGarmin (local only; docs/infra/DEPLOY.md).
# A Job made from the garmin-sync-day CronJob must start a real sync run that ends `succeeded`.
# On exit after its login (pass or fail) it expires the Garmin session again, so the local CronJobs skip
# until the next login; make mock-clean deletes the check's own mock rows.
# Usage: deploy/scripts/sync-e2e.sh <local-context>        (deploy.sh and e2e.sh call it at their end)
# Env:   SYNC_E2E_BASE_URL (default https://localhost/autonomics), SYNC_E2E_STEP (poll step seconds, default 2),
#        SYNC_E2E_DEADLINE (seconds each wait may take, default 300).
set -euo pipefail
source "$(dirname "$0")/site.sh"
LOCAL_CONTEXT=$(site_value AUTONOMICS_LOCAL_CONTEXT)
# Never against production: the mock exists only on the local cluster, and the proof logs in with a mock password.
if [[ ${1:-} != "${LOCAL_CONTEXT}" ]]; then
	echo "sync-e2e.sh runs against ${LOCAL_CONTEXT} only (got '${1:-}')" >&2
	exit 2
fi
[[ -z ${AUT_LOCK_local_cluster:-} ]] && exec bash "$(dirname "$0")/../../tools/resource-lock.sh" local-cluster run "${0##*/}" bash "$0" "$@"

KUBE_CONTEXT="$1"
BASE="${SYNC_E2E_BASE_URL:-https://localhost/autonomics}"
STEP="${SYNC_E2E_STEP:-2}"
DEADLINE="${SYNC_E2E_DEADLINE:-300}"
JOB=garmin-sync-e2e
K=(kubectl --context="${KUBE_CONTEXT}" -n autonomics)

fail() {
	echo "FAIL  $*" >&2
	exit 1
}

expire_session() {
	kubectl --context="${KUBE_CONTEXT}" -n autonomics-storage exec deploy/postgres -- \
		psql -U postgres -d autonomics -c \
		"UPDATE garmin_auth_state SET status = 'Expired', access_token = NULL, refresh_token = NULL, client_id = NULL, access_expires_at = NULL WHERE id = 1" >/dev/null
}

runs() {
	curl -sk --max-time 20 "${BASE}/api/sync/runs?limit=10" || true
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

found=""
logged_in=0
restore_auth() {
	local rc=$?
	trap - EXIT
	if ((logged_in)); then
		if expire_session; then
			echo "restored  Garmin session expired (found '${found:-unknown}'); local CronJobs skip until a login"
		else
			echo "FAIL  could not expire the Garmin session: the local CronJobs keep syncing MockGarmin" >&2
			if ((rc == 0)); then rc=1; fi
		fi
	fi
	exit "${rc}"
}
trap restore_auth EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

echo "0/7 reading the Garmin session state..."
status_body=$(curl -sk --max-time 15 "${BASE}/api/auth/garmin/status" || true)
found=$(jq -r '.status // empty' <<<"${status_body}" 2>/dev/null || true)

echo "1/7 restarting MockGarmin for a fresh state..."
"${K[@]}" rollout restart deploy/mock-garmin
"${K[@]}" rollout status deploy/mock-garmin --timeout=120s

echo "2/7 logging in against the mock..."
login_status=""
logged_in=1
for attempt in 1 2 3 4 5; do
	login=$(curl -sk --max-time 15 -X POST -H 'Content-Type: application/json' -d '{"password":"mock-password"}' "${BASE}/api/auth/garmin/login" || true)
	login_status=$(jq -r '.status // empty' <<<"${login}" 2>/dev/null || true)
	login_type=$(jq -r '.type // empty' <<<"${login}" 2>/dev/null || true)
	if [[ ${login_status} == connected || ${login_status} == notConfigured || ${login_type} == urn:autonomics:problem:garmin-not-configured ]]; then
		break
	fi
	if [[ ${login_type} == urn:autonomics:problem:garmin-already-connected ]]; then
		expire_session
		continue
	fi
	if ((attempt < 5)); then
		sleep "${STEP}"
	fi
done
if [[ ${login_status} != connected ]]; then
	fail "login answered '${login_status:-nothing}' (not connected); if it is notConfigured run: make garmin-secret-upload"
fi

echo "3/7 waiting for the login's catch-up sync to finish..."
wait_for "the catch-up sync to finish" 'all(.[]; .status != "running")'

echo "4/7 creating a Job from the CronJob..."
"${K[@]}" delete job "${JOB}" --ignore-not-found
"${K[@]}" create job "${JOB}" --from=cronjob/garmin-sync-day
waited_rc=0
"${K[@]}" wait --for=condition=complete --timeout=120s "job/${JOB}" || waited_rc=$?
joblog=$("${K[@]}" logs "job/${JOB}" 2>&1 || true)
if ((waited_rc != 0)); then
	echo "${joblog}" >&2
	fail "Job ${JOB} did not complete"
fi

echo "5/7 reading the trigger's answer..."
first=$(head -n 1 <<<"${joblog}")
trigger_status=$(jq -r '.status // empty' <<<"${first}" 2>/dev/null || true)
trigger_kind=$(jq -r '.trigger // empty' <<<"${first}" 2>/dev/null || true)
run_id=$(jq -r '.id // empty' <<<"${first}" 2>/dev/null || true)
if [[ ${trigger_status} != running || ${trigger_kind} != schedule || -z ${run_id} ]]; then
	echo "${joblog}" >&2
	fail "the trigger did not start a scheduled run (status '${trigger_status}', trigger '${trigger_kind}')"
fi

echo "6/7 waiting for run ${run_id} to finish..."
wait_for "run ${run_id} to leave running" "any(.[]; .id == ${run_id} and .status != \"running\")"

echo "7/7 checking the outcome..."
final=$(runs)
status=$(jq -r ".[] | select(.id == ${run_id}) | .status" <<<"${final}")
daily=$(jq -r ".[] | select(.id == ${run_id}) | .dailyUpserts" <<<"${final}")
activities=$(jq -r ".[] | select(.id == ${run_id}) | .activitiesAdded" <<<"${final}")
if [[ ${status} != succeeded ]]; then
	fail "sync run ${run_id} ended '${status}', expected succeeded: $(jq -c ".[] | select(.id == ${run_id})" <<<"${final}")"
fi
echo "ok    sync run ${run_id} succeeded (${daily} daily, ${activities} activities)"
