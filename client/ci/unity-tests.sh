#!/usr/bin/env bash
# Applies the project settings and runs all tests inside Unity. What the first real run proved: client/README.md.
# The reports stay in client/Build/tests, for ci/handover.py. The logs do not: they are not public.
set -euo pipefail
cd "$(dirname "$0")/.."
. ci/versions.sh
log=$(mktemp -d)
mkdir -p Build/tests
# Every run prints these, and they mean nothing: no sound card, and packages with "Exceptions" in a file name. Whole lines only, so
# a real error that Unity writes behind one of them is still shown.
noise="ALSA lib [a-z]+\.c:[0-9]+:\([a-z_]+\) (function [a-z_]+ returned error|Evaluate error|error evaluating [a-z]+)(: No such file or directory)?|Start importing Packages/[A-Za-z0-9./_-]+Exceptions\.json using Guid\([0-9a-f]+\) \(TextScriptImporter\) -> \(artifact id: '[0-9a-f]+'\) in [0-9.e-]+ seconds"
# Seconds. A normal call takes less than one minute. What hangs says where it stands and is ended, so that the licence goes back.
run() {
  local name=$1 limit=${UNITY_LIMIT:-$2} code=0 hung= pid; shift 2
  "$UNITY_ROOT/Editor/Unity" -batchmode -nographics -projectPath "$PWD" -logFile "$log/$name" "$@" > "$log/$name.out" 2>&1 & pid=$!
  local end=$((SECONDS + limit))
  while kill -0 "$pid" 2> /dev/null; do
    if [ "$SECONDS" -ge "$end" ]; then hung=yes; break; fi
    sleep 0.2
  done
  if [ "$hung" ]; then
    echo "unity: $name did not end within ${limit}s. Its stacks:"
    { bash ci/stacks.sh "$pid" "$log/$name.out" 2>&1 | python3 -I ci/redact.py; } || echo "unity: no stacks, or the filter failed"
    stop "$pid"
  fi
  wait "$pid" 2> /dev/null || code=$?
  [ -z "$hung" ] || code=124
  python3 -I ci/redact.py < "$log/$name" > "$log/$name.shown" || { echo "unity: no log of $name, or the filter failed"; code=1; }
  grep -vxE "$noise" "$log/$name.shown" | grep -E 'error|Exception|warning CS|project setup' | sort -u | head -n 60 || true
  if [ "$code" = 124 ] || [ "$code" = 137 ]; then
    [ "$hung" ] || echo "unity: $name was killed, and not by us: the machine does that when its memory is full"
    # Editor/Tests/SaysWhichTest.cs writes a line at the start of each test.
    last=$(sed -n 's/^test begins: \([A-Za-z0-9_.]*\)$/\1/p' "$log/$name.shown" | tail -n 1)
    echo "unity: the last test that began in $name: ${last:-none}"
    tail -n 150 "$log/$name.shown"
  fi
  echo "unity: $name ended with $code"
  return $code
}
stop() {
  kill "$1" 2> /dev/null || true
  for _ in $(seq 40); do kill -0 "$1" 2> /dev/null || break; sleep 0.5; done
  kill -9 "$1" 2> /dev/null || true
  # What a cut off run leaves would be in the way of the next: the scene of the test runner and the state of the editor.
  mkdir "$log/left.$1"
  for left in Assets/InitTestScene*.unity Assets/InitTestScene*.unity.meta Temp; do [ ! -e "$left" ] || mv "$left" "$log/left.$1/"; done
}
# tests <name> <what Unity is told...>. One test that hangs must not hide the others: they run again without it, three times at most.
red=0
tests() {
  local name=$1 again=0 without= code last; shift
  while :; do
    code=0 last=
    run "$name" 240 -runTests -testResults "$log/$name.xml" "$@" ${without:+-testFilter "$without"} || code=$?
    [ "$code" = 0 ] || red=1
    [ ! -f "$log/$name.xml" ] || cp "$log/$name.xml" "Build/tests/$name.xml"
    [ "$code" = 124 ] || read_report "$log/$name.xml" || red=1
    if [ "$code" != 124 ] || [ -z "$last" ]; then return 0; fi
    if [ "$again" = 3 ]; then echo "unity: $name: too many hang. What comes after $last did not run"; return 0; fi
    # Regular expressions, and ! means without: the test framework's reference-command-line.md.
    without="${without:+$without;}!^${last//./\\.}(\\(|\$)"
    again=$((again + 1)); name="${name%-again*}-again$again"
    echo "unity: once more without $last"
  done
}
# A run without tests also ends well, so the report must name some.
read_report() {
  python3 -I - "$1" <<'P' 2>&1 | python3 -I ci/redact.py
import sys, xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
# Whole lines only: redact.py cannot know half a value. It cuts long lines itself.
for case in root.iter("test-case"): print(case.get("result"), case.get("fullname"), *(case.findtext("failure/message") or "").strip().splitlines()[:40], sep="\n  ")
if root.get("failed") != "0" or int(root.get("passed", 0)) < 1: sys.exit("unity: tests FAILED")
P
}
run settings 600 -quit -executeMethod Game.Editor.ProjectSetup.Apply || exit 1
tests EditMode -testPlatform EditMode
# One call for each test assembly that is not for the editor alone.
grep -rlF UNITY_INCLUDE_TESTS --include='*.asmdef' Assets | xargs -r grep -LE '"includePlatforms": *\[ *"Editor" *\]' | sort > "$log/assemblies"
[ -s "$log/assemblies" ] || { echo "unity: no test assemblies found"; exit 1; }
while read -r file <&3; do
  assembly=$(basename "$file" .asmdef)
  tests "PlayMode-$assembly" -testPlatform PlayMode -assemblyNames "$assembly"
done 3< "$log/assemblies"
[ "$red" = 0 ] || { echo "unity: RED"; exit 1; }
