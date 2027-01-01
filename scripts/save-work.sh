#!/usr/bin/env bash
# Commits AND pushes everything in this work folder. Run it after every step: what is only on this machine can be lost.
#   scripts/save-work.sh "<what you did>"
# It starts no check: scripts/ci.sh asks for one. Unfinished work is fine, it is your own branch. It refuses main, open clashes and anything that looks like a secret.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
# shellcheck disable=SC2015
[ $# = 1 ] && [ -n "$1" ] || die 2 "usage: scripts/save-work.sh \"<what you did>\""
need git python3
cd "$(git rev-parse --show-toplevel)"
branch=$(git branch --show-current)
[ -n "$branch" ] || die 2 "you are on no branch, so this could get lost. First: git switch -c <name>"
[ "$branch" != "$MAIN" ] || die 2 "this is $MAIN. Work belongs on its own branch, notes go through scripts/save-notes.sh."
[ -z "$(git ls-files -u)" ] || die 2 "a clash is not settled yet: $(git diff --name-only --diff-filter=U | tr '\n' ' ')"
python3 -I scripts/lint_project.py --secrets || die 2 "nothing was saved. Take the secret out first."
git add -A
if git diff --cached --quiet; then say "nothing new to commit"; else git commit -q -m "$1"; fi
if ! git remote get-url origin >/dev/null 2>&1; then say "committed $(git rev-parse --short HEAD). There is no remote, so it is ONLY on this machine."; exit 0; fi
git push -q -u origin "HEAD:refs/heads/$branch" || die 3 "committed, but NOT pushed. If origin/$branch has newer work, join it first. Never force."
say "saved and pushed: $branch at $(git rev-parse --short HEAD)"
