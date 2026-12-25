#!/usr/bin/env bash
# The server's tests, on a real Postgres 16 that they start and remove themselves.
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test server/Game.Server.Tests
