set -e
bash server/install-postgres.sh >/dev/null 2>&1 || true
nproc
dotnet test server/Game.Server.Tests -c Release --filter "FullyQualifiedName~ReplayTests" --logger "console;verbosity=detailed" 2>&1 | grep -E "replays a sec|small|worst|error|Passed|Failed"
