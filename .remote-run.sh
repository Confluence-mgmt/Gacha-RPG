bash server/install-postgres.sh >/dev/null 2>&1
dotnet build server/Game.Server.Tests -v q -nologo 2>&1 | grep -E "error|warn|Elapsed" | sort -u | cut -c1-400 | head -40
dotnet test server/Game.Server.Tests --no-build --nologo --filter "FullyQualifiedName~Tests.Growth" 2>&1 | grep -vE "^\[xUnit|^   at (Xunit|System)|^--- End" | tail -170 | cut -c1-900
exit ${PIPESTATUS[0]}
