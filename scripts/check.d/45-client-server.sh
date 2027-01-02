#!/usr/bin/env bash
# The app's own net code and sign-in against the real server on a real Postgres 16. Without Postgres it is red, never skipped.
set -euo pipefail
. scripts/check.d/lib.sh
. scripts/check.d/postgres.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test client/Dotnet/ServerTests
# A robot plays the first days with the app's own pages (T-213). A program of its own, because the app keeps much in memory once for a program.
ran 'Passed! .*Passed: +[1-9]' dotnet test client/Dotnet/RealServer
