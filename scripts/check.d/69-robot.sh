#!/usr/bin/env bash
# The robot that plays the real app (T-254), as far as it can be proved without the app.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests' python3 -I tools/robot/test_robot.py
