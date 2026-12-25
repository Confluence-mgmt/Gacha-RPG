#!/bin/bash
dotnet build server/Game.Server.Tests -v q -nologo > b.log 2>&1; grep -E "error" b.log | sort -u | cut -c1-300 | head -60; tail -3 b.log
