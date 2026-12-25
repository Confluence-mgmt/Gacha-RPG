#!/usr/bin/env bash
# The server's tests, on a real Postgres 16 that they start and remove themselves.
set -euo pipefail
. scripts/check.d/lib.sh
if [ -n "${GITHUB_ACTIONS:-}" ] && [ ! -x /usr/lib/postgresql/16/bin/initdb ]; then bash server/install-postgres.sh; fi
ran 'Passed! .*Passed: +[1-9]' dotnet test server/Game.Server.Tests
