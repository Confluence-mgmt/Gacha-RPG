#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
B(){ dotnet build server/Game.Server.Tests -v q -nologo 2>&1 | grep -E "error|warn" | sort -u | head -5; }
T(){ dotnet test server/Game.Server.Tests --no-build --filter "$1" 2>&1 | grep -E "^ *Failed |Passed!|Failed!"; }
B
for i in $(seq 12); do T "FullyQualifiedName~GuildLeaveTests"; done
T "FullyQualifiedName~Tests.Social|FullyQualifiedName~Tests.Privacy"
sed -i 's/Hide("dead", "A mark/Show("dead", "A mark/' server/Game.Server/Social/GuildsLeave.cs; B; echo mutated; T "FullyQualifiedName~GuildLeaveTests"
