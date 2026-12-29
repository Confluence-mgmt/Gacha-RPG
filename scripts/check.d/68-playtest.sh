#!/usr/bin/env bash
# The game for a Windows computer (T-211): its program with a real Postgres 16, and what makes the folder. The folder itself is made and tried in .github/workflows/playtest.yml.
set -euo pipefail
. scripts/check.d/lib.sh
. scripts/check.d/postgres.sh
ran '^Ran [1-9][0-9]* tests' python3 -I tools/playtest/test_playtest.py
ran 'Passed! .*Passed: +[1-9]' dotnet test tools/playtest/Game.Playtest.Tests
