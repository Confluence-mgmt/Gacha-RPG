#!/usr/bin/env bash
# The server's tests, on a real Postgres 16 that they start and remove themselves.
# CHECK_PART is server-1, server-2, server-3 or anything else for all. The third part is "in neither of the others", so no test is left out.
set -euo pipefail
. scripts/check.d/lib.sh
. scripts/check.d/postgres.sh
first= second= third=
# About a third of the time each, see the list of the slowest classes at the end of a run. Move a folder when a part takes too long.
for folder in Admin Battles Matching Rooms; do
  first+="|FullyQualifiedName~Game.Server.Tests.$folder." third+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Arena Data Equipment Growth Privacy Selling Social Summon; do
  second+="|FullyQualifiedName~Game.Server.Tests.$folder." third+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
case ${CHECK_PART:-all} in
  server-1) only=(--filter "${first:1}") ;; server-2) only=(--filter "${second:1}") ;; server-3) only=(--filter "${third:1}") ;; *) only=() ;;
esac
found=server/Game.Server.Tests/bin/Debug/net10.0/one-connection.txt # TestServer.cs writes it. The tests of the watch itself do too
rm -f "$found"
timed dotnet test server/Game.Server.Tests "${only[@]}" || { [ ! -f "$found" ] || sort -u "$found"; exit 1; }
