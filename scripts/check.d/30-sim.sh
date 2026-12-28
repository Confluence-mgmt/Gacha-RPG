#!/usr/bin/env bash
set -euo pipefail
. scripts/check.d/lib.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test sim/Game.Sim.Tests --filter 'FullyQualifiedName!~ReplayCostTests'
# What a tick costs is measured with nothing else in the process.
ran 'Passed! .*Passed: +[1-9]' dotnet test sim/Game.Sim.Tests --no-build --filter 'FullyQualifiedName~ReplayCostTests'
