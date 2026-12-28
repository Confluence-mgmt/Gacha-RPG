#!/usr/bin/env bash
# Puts Unity's Android part, and the JDK, SDK and NDK that go with it, into the Unity that client/ci/install-unity.sh installed: where Unity Hub
# puts them, so Unity finds them by itself. Straight from Unity and Google, each checked against android-parts.txt. No login, no licence.
#   tools/phone/install-android.sh [the list]
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
. "$here/../../client/ci/versions.sh"
list=${1:-$here/android-parts.txt}
into="$UNITY_ROOT/Editor/Data/PlaybackEngines/AndroidPlayer"
temp=$(mktemp -d "${RUNNER_TEMP:-/tmp}/android-XXXXXX")
trap 'rm -rf "$temp"' EXIT
[ ! -e "$into" ] || { echo "install-android: there is one already: $into"; exit 1; }

# Into a file, so curl may begin again by itself: it goes on where the file ends, or starts the file anew.
# One that stands still for a minute counts as broken.
fetch() {
  curl -fsSL --retry 3 --retry-all-errors --speed-limit 1000 --speed-time 60 -o "$2" "$1" || { echo "install-android: could not fetch $1"; return 1; }
}
part() {
  local number=$1 want=$2 url=$3 folder=$4 rename=${5:-} file="$temp/$1.file" out="$temp/$1" got
  fetch "$url" "$file"
  got=$(sha256sum "$file" | cut -d' ' -f1)
  [ "$got" = "$want" ] || { echo "install-android: wrong checksum for $url: $got"; return 1; }
  case $url in *.pkg) python3 -I "$here/unpack_pkg.py" "$file" "$out" ;; *) mkdir "$out"; unzip -q "$file" -d "$out" ;; esac
  rm "$file"
  [ -z "$rename" ] || mv "$out/${rename%%>*}" "$out/${rename##*>}"
  echo "install-android: ok: $url"
}
number=0 running=()
while read -r line; do
  number=$((number + 1))
  # shellcheck disable=SC2086
  part $number $line & running+=($!)
done < <(grep -v '^#' "$list")
for one in "${running[@]}"; do wait "$one" || { echo "install-android: FAILED"; exit 1; }; done
number=0
while read -r _ _ folder _; do
  number=$((number + 1))
  mkdir -p "$into/$folder"
  # They only add to each other: what is there twice is a fault.
  for thing in "$temp/$number"/*; do
    [ ! -e "$into/$folder/${thing##*/}" ] || { echo "install-android: two parts bring $folder/${thing##*/}"; exit 1; }
    mv "$thing" "$into/$folder/"
  done
done < <(grep -v '^#' "$list")
df -h "$UNITY_ROOT" | tail -1
echo "install-android: ok, $number parts"
