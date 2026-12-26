#!/usr/bin/env bash
# The one command that proves the work. Runs the project rules, then every step in scripts/check.d in number order.
#   scripts/check.sh            all of it
#   scripts/check.sh <part>     server-1, server-2, client or others: together the same as all of it. GitHub runs them side by side
# A ticket adds its own step file there, so parallel tickets never edit this file.
#   10 format and secret scan, 20 config and strings, 30 sim, 40 server, 50 client, 60 art tools, 90 banned words (Phase 9)
set -euo pipefail
cd "$(dirname "$0")/.."
export PYTHONDONTWRITEBYTECODE=1
part=${1:-all}
case $part in all | others | client | server-1 | server-2) ;; *) echo "check: FAILED (no part is called '$part')"; exit 2 ;; esac
steps=0
if [ "$part" = all ] || [ "$part" = others ]; then
  echo "== project rules (tickets, rulings, secrets)"
  python3 -I scripts/lint_project.py
fi
for step in scripts/check.d/[0-9]*.sh; do
  # The step of the server is cut in two, the two of the client have a part of their own. A new step is in "others" by itself.
  case $part:$step in
    others:scripts/check.d/40-server.sh | others:scripts/check.d/45-client-server.sh | others:scripts/check.d/50-client.sh) continue ;;
    server-*:scripts/check.d/40-server.sh | client:scripts/check.d/45-client-server.sh | client:scripts/check.d/50-client.sh | all:* | others:*) ;;
    *) continue ;;
  esac
  echo "== $step"
  SERVER_PART=$part bash "$step" || { echo "check: FAILED ($step)"; exit 1; }
  steps=$((steps + 1))
done
[ "$steps" -gt 0 ] || { echo "check: FAILED (no steps found)"; exit 1; }
echo "check: PASSED ($part, $steps steps)"
