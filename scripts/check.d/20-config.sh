#!/usr/bin/env bash
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test shared/Game.Config.Tests
# The command people use by hand must work too.
ran '^config: ok, version ' dotnet run --no-build --project tools/validator -- config
