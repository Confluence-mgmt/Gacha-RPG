#!/usr/bin/env bash
# The economy simulator (spec 11.5): its tests live 1,000 players through 90 days on the shipped config, see tools/economy/REPORT.md.
# "Release", because it runs several times as fast.
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test -c Release tools/economy/Game.Economy.Tests
