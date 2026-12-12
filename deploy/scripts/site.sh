#!/usr/bin/env bash
# Reads deploy/site.env (docs/infra/DEPLOY.md, "Site settings"). Sourced by the deploy scripts.
# `site_value KEY` prints the last value of KEY and fails when the key is missing or empty. The file is parsed, never
# sourced: the production host rule holds backticks.
SITE_ENV="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/site.env"

site_value() {
	local key=$1 value
	value=$(sed -n "s/^${key}=//p" "${SITE_ENV}" 2>/dev/null | tail -n 1)
	if [[ -z ${value} ]]; then
		echo "site setting ${key} is missing or empty in ${SITE_ENV}" >&2
		exit 2
	fi
	printf '%s\n' "${value}"
}
