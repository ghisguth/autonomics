#!/usr/bin/env bash
# Reads deploy/site.env and, when it exists, deploy/site.local.env (docs/infra/DEPLOY.md, "Site settings"). Sourced by
# the deploy scripts. `site_value KEY` prints the last value of KEY and fails when the key is missing or empty. The
# files are parsed, never sourced: the production host rule holds backticks. The override wins key by key.
SITE_ENV="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/site.env"
SITE_LOCAL_ENV="$(dirname "${SITE_ENV}")/site.local.env"

site_value() {
	local key=$1 value="" file found
	for file in "${SITE_ENV}" "${SITE_LOCAL_ENV}"; do
		[[ -f ${file} ]] || continue
		found=$(sed -n "s/^${key}=//p" "${file}" 2>/dev/null | tail -n 1)
		[[ -n ${found} ]] && value=${found}
	done
	if [[ -z ${value} ]]; then
		echo "site setting ${key} is missing or empty in ${SITE_ENV}" >&2
		exit 2
	fi
	printf '%s\n' "${value}"
}
