#!/usr/bin/env bash
# The robot that plays the real app (T-254), as far as it can be proved without the app: against a pretend one.
set -euo pipefail
. scripts/check.d/lib.sh
# For the film. Nobody's own computer gets packages from a test: there, a missing ffmpeg makes the tests red.
if [ -n "${GITHUB_ACTIONS:-}" ] && ! command -v ffmpeg > /dev/null; then sudo NEEDRESTART_SUSPEND=1 apt-get update -q && sudo NEEDRESTART_SUSPEND=1 apt-get install -yq --no-install-recommends ffmpeg; fi
ran '^Ran [1-9][0-9]* tests' python3 -I tools/robot/test_robot.py
