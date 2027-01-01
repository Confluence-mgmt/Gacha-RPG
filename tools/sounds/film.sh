#!/usr/bin/env bash
# The first fight and the menus as they sound, for a person to listen to: fight.wav, menus.wav and fight.txt (what sounded when).
# tools/sounds/film.sh <folder>
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out=$(mkdir -p "$1" && cd "$1" && pwd)
mkdir -p "$out/music"
for track in "$here"/../../client/Assets/Game/Sound/Resources/Music/*.ogg; do
  ffmpeg -v error -y -i "$track" -ar 48000 -ac 2 -c:a pcm_s16le "$out/music/$(basename "$track" .ogg).wav"
done
SOUND_MUSIC="$out/music" SOUND_OUT="$out" dotnet test "$here/../../client/Dotnet/Tests" --nologo -v q --filter "FullyQualifiedName~FightMixTests.TheFightGoesToItsEnd"
python3 "$here/menus.py" "$out"
ffmpeg -hide_banner -nostats -i "$out/fight.wav" -af ebur128=peak=true -f null - 2>&1 | grep -E "^ +(I|LRA|Peak):"
# CI measures the mix without the music, which it cannot unpack. Here it is measured with it.
SOUND_MUSIC="$out/music" dotnet test "$here/../../client/Dotnet/Tests" --nologo --no-build -v q --filter "FullyQualifiedName~FightMixTests"
