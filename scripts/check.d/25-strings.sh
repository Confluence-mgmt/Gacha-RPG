#!/usr/bin/env bash
# Names and text load, and no display term stands outside /strings.
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test shared/Game.Strings.Tests
