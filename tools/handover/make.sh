#!/usr/bin/env bash
# Makes the whole folder for artists, sound designers and voice studios: client/Build/handover/for-artists-<day>-<commit>, and a zip of it beside it.
#   tools/handover/make.sh            about two minutes: the pages of the game are all built once, to see what stands on them
# Needs dotnet and python3, as the check does. What it is: README.md beside this file.
set -euo pipefail
cd "$(dirname "$0")/../.."
out="client/Build/handover/for-artists-$(date -u +%F)-$(git rev-parse --short=9 HEAD)"
if [ -e "$out" ] || [ -e "$out.zip" ]; then echo "handover: $out is there already. Take it away if you want it anew"; exit 2; fi
# The test writes the facts out of the running code, and proves the lists on the way.
dotnet test client/Dotnet/Tests --filter "FullyQualifiedName~Game.Client.Tests.HandOverListTests." || { echo "handover: the lists are not right, see above. Nothing was made"; exit 1; }
python3 -I tools/handover/make.py "$out"
python3 -I -c 'import shutil, sys; shutil.make_archive(sys.argv[1], "zip", "client/Build/handover", sys.argv[1].split("/")[-1])' "$out"
echo "handover: $out.zip"
