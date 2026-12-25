#!/usr/bin/env bash
# The one command that proves the work. Runs the project rules, then every step in scripts/check.d in number order.
# A ticket adds its own step file there, so parallel tickets never edit this file.
#   10 format and secret scan, 20 config and strings, 30 sim, 40 server, 50 client, 60 art tools, 90 banned words (Phase 9)
set -euo pipefail
cd "$(dirname "$0")/.."
export PYTHONDONTWRITEBYTECODE=1
echo "== project rules (tickets, rulings, secrets)"
python3 -I scripts/lint_project.py
steps=0
for step in scripts/check.d/[0-9]*.sh; do
  echo "== $step"
  bash "$step" || { echo "check: FAILED ($step)"; exit 1; }
  steps=$((steps + 1))
done
[ "$steps" -gt 0 ] || { echo "check: FAILED (no steps found)"; exit 1; }
echo "check: PASSED ($steps steps)"
