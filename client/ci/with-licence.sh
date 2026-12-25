#!/usr/bin/env bash
# Activates Unity, runs one command, and gives the licence back at the end, also when the command failed.
#   client/ci/with-licence.sh <command> [arguments]
# Reads UNITY_SERIAL or UNITY_LICENSE, and UNITY_EMAIL and UNITY_PASSWORD. Exit 9 means: Unity refused the login. It tries once
# and never looks for a way round a refusal. Unity's own page for this:
# https://docs.unity3d.com/6000.3/Documentation/Manual/ManagingYourUnityLicense.html
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
. "$here/versions.sh"
umask 077
unity="$UNITY_ROOT/Editor/Unity"
private=$(mktemp -d)
folder="$HOME/.local/share/unity3d/Unity"; file="$folder/Unity_lic.ulf"
seat=""
has() { if [ -n "${!1:-}" ]; then echo "licence: $1 is set"; else echo "licence: $1 is NOT set"; fi; }
show() { python3 -I "$here/redact.py" < "$private/log" | grep -iE 'licen|entitle|serial|activat|error|fail|refus|seat|exit' | tail -n 60 || true; }

finish() {
  local code=$?
  trap - EXIT
  if [ -n "$seat" ]; then
    "$unity" -batchmode -nographics -quit -returnlicense -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -logFile "$private/log" > /dev/null 2>&1 \
      && echo "licence: given back" || { echo "licence: could NOT be given back"; show; }
  fi
  rm -rf "$private" "$file"
  exit $code
}
trap finish EXIT
trap 'exit 130' INT TERM

for name in UNITY_SERIAL UNITY_LICENSE UNITY_EMAIL UNITY_PASSWORD; do has "$name"; done
mkdir -p "$folder"
code=0
if [ -n "${UNITY_SERIAL:-}" ]; then
  echo "licence: activating with the serial"
  seat=yes
  "$unity" -batchmode -nographics -quit -serial "$UNITY_SERIAL" -username "${UNITY_EMAIL:-}" -password "${UNITY_PASSWORD:-}" -logFile "$private/log" > /dev/null 2>&1 || code=$?
elif [ -n "${UNITY_LICENSE:-}" ]; then
  echo "licence: using the licence file"
  printf '%s' "$UNITY_LICENSE" > "$file"
  python3 -I "$here/licence_file.py" "$file" || true
  "$unity" -batchmode -nographics -quit -logFile "$private/log" > /dev/null 2>&1 || code=$?
else
  echo "licence: there is neither UNITY_SERIAL nor UNITY_LICENSE"; exit 9
fi
show
[ $code = 0 ] || { echo "licence: REFUSED, Unity ended with $code"; exit 9; }
echo "licence: ok"
# What runs now never sees the login.
env -u UNITY_SERIAL -u UNITY_LICENSE -u UNITY_EMAIL -u UNITY_PASSWORD "$@"
