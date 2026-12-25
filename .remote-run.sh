set -e
bash server/install-postgres.sh
dotnet test server/Game.Server.Tests > /tmp/l 2>&1 || true
grep -A8 -E "^  Failed |error|Failed!|Passed!" /tmp/l | cut -c1-300 | head -200
