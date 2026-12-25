#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
dotnet build server/Game.Server.Tests -v q -nologo 2>&1 | grep -E "error|warn" | sort -u | cut -c1-300 | head -40
dotnet test server/Game.Server.Tests --no-build --filter "FullyQualifiedName~Tests.Privacy|FullyQualifiedName~Tests.Social|FullyQualifiedName~StartTests|FullyQualifiedName~Tests.Admin|FullyQualifiedName~FeatureTests" > t.log 2>&1
grep -E "error|Failed |Passed!|Failed!|Error Message|Assert|Expected|Actual|String:|Found|Exception|Tests.cs:line" -A2 t.log | grep -vE "xUnit.net|^--$" | cut -c1-500 | awk '!x[$0]++' | head -190
