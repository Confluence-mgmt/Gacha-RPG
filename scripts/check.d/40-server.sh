#!/usr/bin/env bash
# The server's tests, on a real Postgres 16 that they start and remove themselves.
# CHECK_PART is server-1 to server-6, or anything else for all. The last part is "in none of the others", so no test is left out.
set -euo pipefail
. scripts/check.d/lib.sh
. scripts/check.d/postgres.sh
first= second= third= fourth= fifth= rest=
# About a sixth of the time each, see the list of the slowest classes at the end of a run. Move a folder when a part takes too long.
# The last part has the most room, because a new folder falls into it by itself.
for folder in Limits Rooms Selling; do
  first+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in AccountChoice Arena Matching PlayerNames; do
  second+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Configs Data Purchases Social WeeklyRaid; do
  third+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Admin Battles Packs Privacy; do
  fourth+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Equipment Growth LinkEnding StoreGoogle StoreNotices Summon; do
  fifth+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
case ${CHECK_PART:-all} in
  server-1) only=(--filter "${first:1}") ;;
  server-2) only=(--filter "${second:1}") ;;
  server-3) only=(--filter "${third:1}") ;;
  server-4) only=(--filter "${fourth:1}") ;;
  server-5) only=(--filter "${fifth:1}") ;;
  server-6) only=(--filter "${rest:1}") ;;
  *) only=() ;;
esac
found=server/Game.Server.Tests/bin/Debug/net10.0/one-connection.txt # TestServer.cs writes it. The tests of the watch itself do too
rm -f "$found"
timed dotnet test server/Game.Server.Tests "${only[@]}" || { [ ! -f "$found" ] || sort -u "$found"; exit 1; }
