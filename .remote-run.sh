#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
mkdir -p /tmp/pglogs; chmod 777 /tmp/pglogs
sed -i 's|  rm -rf -- "$home"|  cp "$home/data/server.log" /tmp/pglogs/$(basename "$home").log; rm -rf -- "$home"|' server/Game.Server.Tests/temp-postgres.sh
dotnet build server/Game.Server.Tests -v q -nologo 2>&1 | grep -E "error" | sort -u | head
N=${RUNS:-30}
for i in $(seq $N); do dotnet test server/Game.Server.Tests --no-build --filter "FullyQualifiedName~GuildTests.AStormOfCalls" > s$i.log 2>&1; grep -qE "Passed!" s$i.log && echo -n "ok " || { echo "RED $i"; grep -E "Collection:|Exception|40P01|line" s$i.log | cut -c1-400 | sort | uniq -c| head -8; }; done; echo
cat /tmp/pglogs/*.log | grep -A9 "deadlock detected" | cut -c1-420 | head -60
cat /tmp/pglogs/*.log | grep -c "deadlock detected"
