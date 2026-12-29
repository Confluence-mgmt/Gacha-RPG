#!/usr/bin/env bash
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test -c Release tools/balance/Game.Balance.Tests
