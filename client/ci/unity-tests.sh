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
run() {
  local name=$1 code=0; shift
  "$UNITY_ROOT/Editor/Unity" -batchmode -nographics -projectPath "$PWD" -logFile "$log/$name" "$@" > /dev/null 2>&1 || code=$?
  python3 -I ci/redact.py < "$log/$name" > "$log/$name.shown" || { echo "unity: no log of $name, or the filter failed"; code=1; }
  grep -vxE "$noise" "$log/$name.shown" | grep -E 'error|Exception|warning CS|project setup' | sort -u | head -n 60 || true
  echo "unity: $name ended with $code"
  return $code
}
run settings -quit -executeMethod Game.Editor.ProjectSetup.Apply || exit 1
for mode in EditMode PlayMode; do
  code=0; run "$mode" -runTests -testPlatform "$mode" -testResults "$log/$mode.xml" || code=$?
  [ ! -f "$log/$mode.xml" ] || cp "$log/$mode.xml" "Build/tests/$mode.xml"
  # A run without tests also ends well, so the report must name some.
  python3 -I - "$log/$mode.xml" <<'P' 2>&1 | python3 -I ci/redact.py || code=1
import sys, xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
# Whole lines only: redact.py cannot know half a value. It cuts long lines itself.
for case in root.iter("test-case"): print(case.get("result"), case.get("fullname"), *(case.findtext("failure/message") or "").strip().splitlines()[:40], sep="\n  ")
if root.get("failed") != "0" or int(root.get("passed", 0)) < 1: sys.exit("unity: tests FAILED")
P
  [ "$code" = 0 ] || exit 1
done
