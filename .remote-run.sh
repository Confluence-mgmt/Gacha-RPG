#!/bin/bash
bash server/install-postgres.sh >/dev/null 2>&1
dotnet test server/Game.Server.Tests --filter "FullyQualifiedName~Tests.Social|FullyQualifiedName~StartTests|FullyQualifiedName~FeatureTests" > t.log 2>&1
grep -E "error|Failed |Passed!|Failed!|Error Message|Assert|Expected|Actual|String:|Found|Exception|Tests.cs:line" -A2 t.log | grep -vE "xUnit.net|^--$" | cut -c1-500 | awk '!x[$0]++' | head -190
