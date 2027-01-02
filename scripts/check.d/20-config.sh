#!/usr/bin/env bash
# The tests of the config. CHECK_PART is client-1 or client-2, or anything else for all. client-2 is "what is not in client-1", so no test is left out.
set -euo pipefail
. scripts/check.d/lib.sh
first= rest=
for folder in Strength; do # heroes against the sim, many long fights: half of the time
  first+="|FullyQualifiedName~Game.Config.Tests.$folder." rest+="&FullyQualifiedName!~Game.Config.Tests.$folder."
done
case ${CHECK_PART:-all} in client-1) only=(--filter "${first:1}") ;; client-2) only=(--filter "${rest:1}") ;; *) only=() ;; esac
timed dotnet test shared/Game.Config.Tests "${only[@]}"
# The command people use by hand must work too.
[ "${CHECK_PART:-all}" = client-1 ] || ran '^config: ok, version ' dotnet run --no-build --project tools/validator -- config
