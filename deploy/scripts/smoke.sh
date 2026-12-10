#!/usr/bin/env bash
# Smoke requests through Traefik and TLS from the host (the in-cluster e2e calls the Service directly, so it never sees
# the IngressRoute or the certificate). Usage: deploy/scripts/smoke.sh <base-url>
#   smoke.sh https://localhost/autonomics          (make check-batch)
set -euo pipefail
BASE="${1:?usage: smoke.sh <base-url>}"
fail=0
check() {
	local path=$1 expect=$2 code
	code=$(curl -sk -o /dev/null -w '%{http_code}' --max-time 20 "${BASE}${path}" || echo 000)
	if [ "$code" = "$expect" ]; then
		echo "ok    ${code} ${BASE}${path}"
	else
		echo "FAIL  ${code} ${BASE}${path} (expected ${expect})"
		fail=1
	fi
}
check "/" 200
check "/api/status" 200
check "/api/auth/garmin/status" 200   # the auth route through websecure (reads the stored state only)
check "/readyz" 200
check "/swagger/v1" 200
check "/api/internal/sync/garmin" 401   # the token guard answers before routing
exit $fail
