#!/usr/bin/env bash
# A film of a real fight with one hero in front, out of the files of the app (T-260):
#   art-src/units/film.sh u04 film.mp4 [folder with other files: <unit>/animation.json, atlas_0.png] [seconds]
# The same seed each time, so before and after show the same fight. The folder gives the pictures; the ways are those of the files of the project. Needs dotnet and ffmpeg.
set -euo pipefail
cd "$(dirname "$0")/../.."
unit=$1 out=$(realpath -m "$2") art=${3:+$(realpath "$3")} seconds=${4:-12}
home=$(mktemp -d); trap 'rm -rf "$home"' EXIT
others=(u04 u05 u10 u02 u14); looks=$unit
for one in "${others[@]}"; do [ "$one" = "$unit" ] || [ "$(tr ',' '\n' <<< "$looks" | wc -l)" -ge 4 ] || looks+=,$one; done
HERO_LOOKS=$looks HERO_FILM=$home/lines dotnet test client/Dotnet/Tests/Game.Client.Tests.csproj --filter "FullyQualifiedName~HeroesInTheFightTests.Film" > "$home/said" 2>&1 || { tail -20 "$home/said"; exit 1; }
[ -s "$home/lines" ] || { echo "film: the fight wrote nothing"; exit 1; }
total=$((seconds * 60)) parts=4; each=$((total / parts))
mkdir -p "$home/all"; runs=()
for i in $(seq 0 $((parts - 1))); do HERO_ART=$art python3 -I art-src/units/film.py "$home/lines" "$home/$i" $((i * each)) $each & runs+=($!); done
for one in "${runs[@]}"; do wait "$one"; done
n=0; for i in $(seq 0 $((parts - 1))); do for f in "$home/$i"/*.png; do [ -e "$f" ] || continue; mv "$f" "$(printf '%s/all/%05d.png' "$home" $n)"; n=$((n + 1)); done; done
mkdir -p "$(dirname "$out")"; ffmpeg -y -loglevel error -framerate 60 -i "$home/all/%05d.png" -c:v libx264 -pix_fmt yuv420p -crf 20 "$out"
echo "film: $n pictures, $out"
