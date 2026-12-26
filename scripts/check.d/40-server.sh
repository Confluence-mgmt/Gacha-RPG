#!/usr/bin/env bash
# The server's tests, on a real Postgres 16 that they start and remove themselves.
# SERVER_PART is server-1, server-2 or anything else for all. The second part is "not in the first", so no test is in neither.
set -euo pipefail
. scripts/check.d/lib.sh
. scripts/check.d/postgres.sh
first= second=
for folder in Admin Battles Matching Privacy Rooms Social; do # about half of the time. Move one when a part takes too long
  first+="|FullyQualifiedName~Game.Server.Tests.$folder." second+="&FullyQualifiedName!~Game.Server.Tests.$folder."
done
case ${SERVER_PART:-all} in server-1) only=(--filter "${first:1}") ;; server-2) only=(--filter "${second:1}") ;; *) only=() ;; esac
found=server/Game.Server.Tests/bin/Debug/net10.0/one-connection.txt # TestServer.cs writes it. The tests of the watch itself do too
rm -f "$found"
(ran 'Passed! .*Passed: +[1-9]' dotnet test server/Game.Server.Tests "${only[@]}") || { [ ! -f "$found" ] || sort -u "$found"; exit 1; }
