#!/usr/bin/env bash
# Takes the Unity licence for this machine, or gives it back.
#   client/ci/licence.sh take | return
# Reads UNITY_EMAIL, UNITY_PASSWORD and the serial, which is UNITY_SERIAL or stands in the licence file UNITY_LICENSE (ruling R32).
# It tries once. TAKEN is how "take" ended, in the words of GitHub.
# The log is public, so Unity's own log goes to a file that is deleted, and only picked lines are shown, after redact.py.
# https://docs.unity3d.com/6000.3/Documentation/Manual/ManagingYourUnityLicense.html
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
. "$here/versions.sh"
umask 077
private=$(mktemp -d)
# What the sign-in wrote stays for "return", which must know whether it took a licence, but only while nobody has seen its end. It names the
# login, so nobody else on this machine can read it, and "return" deletes it. Nothing hands it over: ci/handover.py takes named files only.
signs_in="$HOME/.unity-sign-in" file="$HOME/.local/share/unity3d/Unity/Unity_lic.ulf"
trap 'rm -rf "$private"; [ "${1:-}" != return ] || rm -rf "$signs_in"' EXIT
# In doubt it did take one. Unity says so before it writes the file, so an end in between leaves only the word: run 52014358896.
took_nothing() { [ ! -e "$file" ] && { [ -e "$signs_in/nothing" ] || { [ -s "$signs_in/log" ] && ! grep -qiE 'successfully activated|activated the entitlement' "$signs_in/log"; }; }; }
mkdir -p "$HOME/.local/share/unity3d/Unity"
[ "${1:-}" = take ] || [ "${1:-}" = return ] || { echo "usage: client/ci/licence.sh take | return"; exit 2; }
# Whoever stops a run while it signs in ends only the shell of that step: Unity goes on behind it and would take the licence after it was given
# back. So the sign-in may come to its end first, a normal one needs 16 s: then the licence is surely on this machine. GitHub gives 5 minutes
# for all that comes after a stop. Whatever Unity runs even then is ended. pgrep shows numbers only, never the words of the call: the serial is one.
unity="$UNITY_ROOT/Editor/Unity "
wait_for() { for _ in $(seq $(($2 * 5))); do pgrep -f "$1" > /dev/null || return 0; sleep 0.2; done; }
if [ "$1" = return ]; then
  if pgrep -f "$unity.*-serial " > /dev/null; then
    echo "licence: the sign-in still runs, so its end comes first"; wait_for "$unity.*-serial " "${SIGN_IN_LIMIT:-60}"
    # Not when the limit ended the waiting: what still runs can take one any moment.
    if ! pgrep -f "$unity" > /dev/null && took_nothing; then
      echo "licence: the sign-in ended by itself and took nothing, so there is nothing to give back"; exit 0
    fi
  fi
  if pgrep -f "$unity" > /dev/null; then
    echo "licence: a Unity still runs and is ended"
    pkill -f "$unity" || true; wait_for "$unity" 10
    pkill -9 -f "$unity" || true; wait_for "$unity" 10
  fi
fi
# Only when "take" itself saw the end, or never came as far as Unity: then there is no folder.
if [ "$1" = return ] && [ "${TAKEN:-}" = failure ] && [ ! -e "$file" ] && { [ -e "$signs_in/nothing" ] || [ ! -d "$signs_in" ]; }; then
  echo "licence: Unity refused the sign-in, so there is nothing to give back" # and no second sign-in: too many could lock the account
  exit 0
fi
for name in UNITY_EMAIL UNITY_PASSWORD; do [ -n "${!name:-}" ] || { echo "licence: $name is not set"; exit 9; }; done
python3 -I "$here/serial.py" "$private/serial" || exit 9
UNITY_SERIAL=$(cat "$private/serial"); export UNITY_SERIAL # redact.py must know it too

way=(-serial "$UNITY_SERIAL") word=activated; [ "$1" = take ] || { way=(-returnlicense); word=returned; }
code=0 log="$private/log"
[ "$1" = return ] || { rm -rf "$signs_in"; mkdir "$signs_in"; log="$signs_in/log"; }
"$UNITY_ROOT/Editor/Unity" -batchmode -nographics -quit "${way[@]}" -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" \
  -logFile "$log" > /dev/null 2>&1 || code=$?
if [ "$1" = take ]; then
  # 129 to 192: somebody ended Unity with a signal, and what it did until then nobody knows. A refusal is 198.
  if { [ $code -le 128 ] || [ $code -gt 192 ]; } && took_nothing; then : > "$signs_in/nothing"; fi
  [ ! -f "$log" ] || mv "$log" "$private/log"
fi
if [ -f "$private/log" ]; then
  python3 -I "$here/redact.py" < "$private/log" > "$private/shown" || { echo "licence: the filter of the log failed, so nothing is shown"; [ $code != 0 ] || code=1; : > "$private/shown"; }
  grep -iE 'licen|entitle|activat|factor|captcha|locked|returned|error' "$private/shown" | cut -c1-300 | tail -n 40 || true
fi
[ $code = 0 ] || { echo "licence: $1 FAILED, Unity ended with $code"; exit 9; }
# Unity's own words in every good run so far. An end that nobody understands counts as a refusal: ci/sign_in.py stops the next run.
grep -q "Successfully $word" "$private/log" || { echo "licence: $1 FAILED, Unity ended well but did not say 'Successfully $word'"; exit 9; }
echo "licence: $1 ok"
