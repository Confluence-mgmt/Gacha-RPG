#!/usr/bin/env bash
# The server's tests, on a real Postgres 16 that they start and remove themselves.
# CHECK_PART is server-1 to server-8, or anything else for all. The last part is "in none of the others", so no test is left out.
set -euo pipefail
. scripts/check.d/lib.sh
. scripts/check.d/postgres.sh
first= second= third= fourth= fifth= sixth= seventh= rest=
# About an eighth of the time each, see the list of the slowest classes at the end of a run. Move a folder when a part takes too long.
# A new folder falls into the last part by itself, until somebody names it here.
for folder in Rooms; do
  first+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Arena Matching; do
  second+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Configs Data Social; do
  third+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Battles Privacy WeeklyRaid; do
  fourth+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Equipment Growth Packs StoreNotices Summon; do
  fifth+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in Admin LinkEnding PlayerNames Selling; do
  sixth+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
for folder in AccountChoice DirectPulls Limits Linking PurchaseDesks Shops StoreGoogle; do
  seventh+="|FullyQualifiedName~Game.Server.Tests.$folder." rest+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
case ${CHECK_PART:-all} in
  server-1) only=(--filter "${first:1}") ;;
  server-2) only=(--filter "${second:1}") ;;
  server-3) only=(--filter "${third:1}") ;;
  server-4) only=(--filter "${fourth:1}") ;;
  server-5) only=(--filter "${fifth:1}") ;;
  server-6) only=(--filter "${sixth:1}") ;;
  server-7) only=(--filter "${seventh:1}") ;;
  server-8) only=(--filter "${rest:1}") ;;
  *) only=() ;;
esac
found=server/Game.Server.Tests/bin/Debug/net10.0/one-connection.txt # TestServer.cs writes it. The tests of the watch itself do too
stuck=server/Game.Server.Tests/bin/Debug/net10.0/stuck.txt # StuckWatch.cs writes it: what the database was at for more than 15 seconds, and who holds it up
stood=server/Game.Server.Tests/bin/Debug/net10.0/stood.txt # StoodWatch.cs writes it: where a test stands that has run for more than two minutes
rm -f "$found" "$stuck" "$stood"
timed dotnet test server/Game.Server.Tests "${only[@]}" || { [ ! -f "$found" ] || sort -u "$found"; [ ! -f "$stuck" ] || tail -n 40 "$stuck"; [ ! -f "$stood" ] || tail -n 300 "$stood"; exit 1; }
