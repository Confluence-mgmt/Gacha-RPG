#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
B(){ dotnet build server/Game.Server.Tests -v q -nologo $1 2>&1 | grep -E "error|warn" | sort -u | head -8; }
T(){ dotnet test server/Game.Server.Tests --no-build --filter "$1" 2>&1 | grep -E "^ *Failed |Passed!|Failed!|pos [0-9]"; }
F="FullyQualifiedName~TheSameStatements"; X="-p:TreatWarningsAsErrors=false"
R=server/Game.Server.Tests/Social/CallStatements.cs; G=server/Game.Server/Social/GuildService.cs; H=server/Game.Server/Social/FriendService.cs
B
for i in $(seq 15); do T "$F"; done
T "FullyQualifiedName~Tests.Social"
cp $R /tmp/R; cp $G /tmp/G; cp $H /tmp/H
echo "== jobs counted too"; sed -i 's/heard.Where(one => one.Call == mine.TraceId)/heard.Where(one => true)/' $R; cmp -s $R /tmp/R && echo BAD; B $X; T "$F"; cp /tmp/R $R
echo "== guild: one more for a code that nobody has"; sed -i 's/^        var blocked = await/        if (step.Other == null) await GuildStore.BlocksAsync(change.Command, to, me, change.Cancel);\n&/' $G; cmp -s $G /tmp/G && echo BAD; B $X; T "$F"; cp /tmp/G $G
echo "== friends: one more for a code that nobody has"; sed -i '0,/^        var code = request.MetId/s//        if (FriendCode.Read(request.Code) is { } typed \&\& await FriendStore.WithCodeAsync(change, typed) == null) await FriendStore.NowAsync(change.Command, change.Cancel);\n&/' $H; cmp -s $H /tmp/H && echo BAD; B $X; T "$F"; cp /tmp/H $H
