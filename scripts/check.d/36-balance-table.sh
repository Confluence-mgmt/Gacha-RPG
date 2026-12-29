#!/usr/bin/env bash
# The table for people. It also refuses a config that is out of balance, with a sentence that says what to change.
# Not in 35-balance.sh: together they took nine and a half minutes on the slowest machine seen.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^balance: ok, 1000 fights' dotnet run -c Release --project tools/balance/Game.Balance
