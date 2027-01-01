#!/usr/bin/env bash
# The orchestrator's way to put notes on main: the .md files at the top, and docs/. Nothing else goes this way.
#   scripts/save-notes.sh "<what is going on now>"
# It writes the Heartbeat line of PROGRESS.md, checks the project rules, commits, joins main and pushes.
# If main is protected on GitHub this is refused there: then notes need a pull request like everything else.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
# shellcheck disable=SC2015
[ $# = 1 ] && [ -n "$1" ] || die 2 "usage: scripts/save-notes.sh \"<what is going on now>\""
need git python3
no_skip_words "$1"
top=$(git rev-parse --show-toplevel 2>/dev/null) || die 2 "there is no git repository here yet. First: git init -b $MAIN, then commit everything once."
cd "$top"
[ "$(git branch --show-current)" = "$MAIN" ] || die 2 "run this in the folder that is on $MAIN."
[ -z "$(git ls-files -u)" ] || die 2 "a clash is not settled yet."
not_notes() { grep -vE '^docs/|^[^/]+\.md$' || true; }
rules() { python3 -I scripts/lint_project.py || die 1 "the project rules are broken, see above. Nothing was pushed."; }

staged=$(git diff --cached --name-only | not_notes)
[ -z "$staged" ] || die 2 "these are not notes and need a branch and a review: $staged"
remote=yes; git remote get-url origin >/dev/null 2>&1 || remote=''
if [ -n "$remote" ]; then
  fetch_all
  ahead=$(git diff --name-only "origin/$MAIN...HEAD" | not_notes)
  [ -z "$ahead" ] || die 2 "your local $MAIN holds commits that nobody checked, with: $ahead"
fi

LINE="Heartbeat: $(date -u +%Y-%m-%dT%H:%MZ) | $1" python3 -I -c '
import os, re, sys
t = open("PROGRESS.md", encoding="utf-8").read()
t, n = re.subn(r"^Heartbeat:.*$", lambda _: " ".join(os.environ["LINE"].split()), t, count=1, flags=re.M)
if n != 1: sys.exit("PROGRESS.md has no line that starts with Heartbeat:")
open("PROGRESS.md", "w", encoding="utf-8").write(t)'
rules
git add -A -- docs ./*.md
left=$(git status --porcelain -- . ':!docs' | sed 's/^...//' | not_notes)
[ -z "$left" ] || say "NOT saved, because these are not notes: $(printf "%s" "$left" | tr "\n" " ")"
git diff --cached --quiet || git commit -q -m "Notes: $1"
[ -n "$remote" ] || { say "committed. There is no remote, so it is only on this machine."; exit 0; }
for _ in 1 2 3; do
  if ! git merge -q --no-edit "origin/$MAIN"; then git merge --abort || true; die 2 "your notes clash with $MAIN. They are committed here. Join by hand."; fi
  rules; no_skip_words "$(git log -1 --format=%B)"
  if git push -q origin "HEAD:refs/heads/$MAIN"; then say "on $MAIN: $(git rev-parse --short HEAD)"; exit 0; fi
  fetch_all
done
die 3 "$MAIN did not take the push. The notes are committed here, not pushed."
