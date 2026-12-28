#!/usr/bin/env bash
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test -c Release tools/balance/Game.Balance.Tests
# The table for people. It also refuses a config that is out of balance, with a sentence that says what to change.
ran '^balance: ok, 1000 fights' dotnet run -c Release --project tools/balance/Game.Balance
