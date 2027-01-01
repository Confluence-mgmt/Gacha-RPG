#!/usr/bin/env bash
# Pushes the current branch, asks for the full check and waits for GitHub's check of exactly this commit. Costs this machine nothing.
#   scripts/ci.sh        commit first
# Exit: 0 green, 1 red (with the end of the log), 2 refused, 3 no answer.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
need git gh python3
cd "$(git rev-parse --show-toplevel)"
find_repo
branch=$(git branch --show-current); sha=$(git rev-parse HEAD)
[ -n "$branch" ] || die 2 "you are on no branch. Make one: git switch -c <name>"
[ "$branch" != "$MAIN" ] || die 2 "not from $MAIN. Work on your own branch."
[ -z "$(git status --porcelain)" ] || die 2 "there are changes that are not committed. Run scripts/save-work.sh \"<what>\" first."
python3 -I scripts/lint_project.py || die 1 "the project rules are broken, see above."
git push -q -u origin "HEAD:refs/heads/$branch" || die 2 "the push was refused. Is there newer work on origin/$branch? Join it first, never force."
ask_check "$sha" "$branch"
say "waiting for the check of ${sha:0:9} on $branch"
code=0; wait_check "$sha" || code=$?
if [ $code = 1 ]; then show_log "$STATE"; die 1 "FAILED ${sha:0:9}"; fi
[ $code = 0 ] || no_answer "$sha"
say "PASSED $sha"
