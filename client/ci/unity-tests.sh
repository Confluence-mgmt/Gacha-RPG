#!/usr/bin/env bash
# Applies the project settings and runs all tests inside Unity. NEVER RUN YET, see client/README.md.
set -euo pipefail
cd "$(dirname "$0")/.."
. ci/versions.sh
log=$(mktemp -d)
run() {
  local name=$1 code=0; shift
  "$UNITY_ROOT/Editor/Unity" -batchmode -nographics -projectPath "$PWD" -logFile "$log/$name" "$@" > /dev/null 2>&1 || code=$?
  python3 -I ci/redact.py < "$log/$name" > "$log/$name.shown" || { echo "unity: no log of $name, or the filter failed"; code=1; }
  grep -E 'error|Exception|warning CS|project setup' "$log/$name.shown" | sort -u | head -n 60 || true
  echo "unity: $name ended with $code"
  return $code
}
run settings -quit -executeMethod Game.Editor.ProjectSetup.Apply || exit 1
for mode in EditMode PlayMode; do
  code=0; run "$mode" -runTests -testPlatform "$mode" -testResults "$log/$mode.xml" || code=$?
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
