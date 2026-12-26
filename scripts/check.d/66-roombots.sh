#!/usr/bin/env bash
# 20 rooms of bots over the real hub, with a bad network and players who quit (T-051). The thousand are not in the check: tools/roombots/README.md
set -euo pipefail
. scripts/check.d/lib.sh
. scripts/check.d/postgres.sh
ran 'Passed! .*Passed: +[1-9]' dotnet test tools/roombots/Game.RoomBots.Tests
