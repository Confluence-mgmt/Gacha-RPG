#!/usr/bin/env bash
# The one command that proves the work. Runs the project rules, then every step in scripts/check.d in number order.
#   scripts/check.sh            all of it
#   scripts/check.sh <part>     one of the parts below: together the same as all of it. GitHub runs them side by side
#   scripts/check.sh <part> --list   only says which steps that are
# A ticket adds its own step file there, so parallel tickets never edit this file.
#   10 format and secret scan, 20 config and strings, 30 sim, 40 server, 50 client, 60 art tools, 90 banned words (Phase 9)
set -euo pipefail
cd "$(dirname "$0")/.."
export PYTHONDONTWRITEBYTECODE=1
part=${1:-all}
case $part in all | rules | config | pictures | tools | balance | art | client-1 | client-2 | client-3 | client-4 | client-5 | client-6 | client-7 | client-8 | client-9 | client-10 | client-11 | client-12 | server-1 | server-2 | server-3 | server-4 | server-5 | server-6 | server-7 | server-8) ;; *) echo "check: FAILED (no part is called '$part')"; exit 2 ;; esac
steps=0
if [ "${2:-}" != --list ] && { [ "$part" = all ] || [ "$part" = rules ]; }; then
  echo "== project rules (tickets, rulings, secrets)"
  python3 -I scripts/lint_project.py
fi
for step in scripts/check.d/[0-9]*.sh; do
  # Whose step it is. The steps of the server and of the app run in all their parts and cut the tests themselves.
  # A new step is in "tools" by itself, so none can be in no part (scripts/tests/test_check_parts.py).
  case $step in
    scripts/check.d/20-config.sh) owner=config ;; # two to five minutes, by the machine
    scripts/check.d/35-balance.sh) owner=balance ;; # three to seven minutes, by the machine
    scripts/check.d/36-balance-table.sh) owner=config ;; # one to two and a half minutes
    scripts/check.d/[123]*) owner=rules ;;
    scripts/check.d/40-server.sh) owner=server-1:server-2:server-3:server-4:server-5:server-6:server-7:server-8 ;;
    scripts/check.d/45-client-server.sh) owner=client-5 ;; # it builds the server
    scripts/check.d/50-client.sh) owner=client-1:client-2:client-3:client-4:client-6:client-7:client-8:client-9:client-10:client-11:client-12:pictures ;; # in pictures those that look at them
    scripts/check.d/60-art.sh) owner=art ;;
    scripts/check.d/65-economy.sh) owner=client-6 ;; # up to two and a half minutes
    scripts/check.d/69-poses.sh) owner=pictures ;; # it needs them too
    *) owner=tools ;;
  esac
  case all:$owner: in *"$part":*) ;; *) continue ;; esac
  steps=$((steps + 1))
  if [ "${2:-}" = --list ]; then echo "$step"; continue; fi
  echo "== $step"
  CHECK_PART=$part bash "$step" || { echo "check: FAILED ($step)"; exit 1; }
done
[ "$steps" -gt 0 ] || { echo "check: FAILED (no steps found)"; exit 1; }
[ "${2:-}" = --list ] || echo "check: PASSED ($part, $steps steps, $SECONDS s)"
