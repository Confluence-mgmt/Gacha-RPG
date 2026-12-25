#!/usr/bin/env bash
# Stop hook for Claude Code. Blocks the session from ending while work is left.
# The session may end only when the file .loop/can-stop exists (the orchestrator
# writes it, with the reason, as AGENTS.md describes).
# Safety valve: after MAX blocks in a row it lets the session end, so it can never spin forever.
set -euo pipefail
cd "${CLAUDE_PROJECT_DIR:-$(pwd)}"
mkdir -p .loop
MAX=30
COUNT_FILE=.loop/stop-blocks

if [ -f .loop/can-stop ]; then
  rm -f "$COUNT_FILE"
  exit 0
fi

n=0
[ -f "$COUNT_FILE" ] && n=$(cat "$COUNT_FILE" 2>/dev/null || echo 0)
case "$n" in ''|*[!0-9]*) n=0 ;; esac
if [ "$n" -ge "$MAX" ]; then
  rm -f "$COUNT_FILE"
  exit 0
fi
echo $((n + 1)) > "$COUNT_FILE"

cat <<'JSON'
{"decision": "block", "reason": "Read PROGRESS.md. If any ticket is free, start it now. You may stop only when no ticket is free: workers are running and will report back, every ticket is merged, every remaining ticket waits on the person, or you are at a one-way door. In that case write the reason in PROGRESS.md on the line that starts with If the loop stands still, why, create .loop/can-stop with that reason, then stop. Delete .loop/can-stop when work resumes."}
JSON
