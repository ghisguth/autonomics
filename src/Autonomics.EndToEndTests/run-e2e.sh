#!/usr/bin/env bash
set -uo pipefail

echo "[e2e] TEST_SERVER_URL = ${TEST_SERVER_URL:-<default>}"
dotnet Autonomics.EndToEndTests.dll
code=$?
echo "[e2e] exit code: $code"
exit $code
