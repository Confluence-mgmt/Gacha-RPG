#!/usr/bin/env bash
# Run this before Unity opens the project, and again after a change in /sim, /shared or the package versions.
# It brings in what is never committed: the NuGet libraries, links to the shared code, and what dotnet says the sim comes to.
set -euo pipefail
cd "$(dirname "$0")/.."
export PATH="${DOTNET_ROOT:-$HOME/.dotnet}:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
rm -rf Assets/Plugins/NuGet
dotnet restore NuGet
dotnet msbuild NuGet -t:CopyToUnity -v:m -nologo
python3 -I ci/link_shared.py
WRITE_SIM_RESULT_FOR_UNITY="$PWD" dotnet test Dotnet/Tests --filter "Name=SimRunsInUnity"
test -s Dotnet/sim-result.txt
echo "prepare: ok"
