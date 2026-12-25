#!/usr/bin/env bash
# Takes the Unity licence for this machine, or gives it back.
#   client/ci/licence.sh take | return
# Reads UNITY_SERIAL, UNITY_EMAIL and UNITY_PASSWORD, and tries once. NEVER RUN YET: there is no UNITY_SERIAL. The log is
# public, so Unity's own log goes to a file that is deleted, and only picked lines are shown, after redact.py.
# https://docs.unity3d.com/6000.3/Documentation/Manual/ManagingYourUnityLicense.html
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
. "$here/versions.sh"
umask 077
private=$(mktemp -d)
trap 'rm -rf "$private"' EXIT
mkdir -p "$HOME/.local/share/unity3d/Unity"
[ "${1:-}" = take ] || [ "${1:-}" = return ] || { echo "usage: client/ci/licence.sh take | return"; exit 2; }
for name in UNITY_SERIAL UNITY_EMAIL UNITY_PASSWORD; do [ -n "${!name:-}" ] || { echo "licence: $name is not set"; exit 9; }; done

way=(-serial "$UNITY_SERIAL"); [ "$1" = take ] || way=(-returnlicense)
code=0
"$UNITY_ROOT/Editor/Unity" -batchmode -nographics -quit "${way[@]}" -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" \
  -logFile "$private/log" > /dev/null 2>&1 || code=$?
if [ -f "$private/log" ]; then
  python3 -I "$here/redact.py" < "$private/log" | grep -iE 'licen|entitle|activat|factor|captcha|locked|returned|error' | cut -c1-300 | tail -n 40 || true
fi
[ $code = 0 ] || { echo "licence: $1 FAILED, Unity ended with $code"; exit 9; }
echo "licence: $1 ok"
