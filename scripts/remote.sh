#!/usr/bin/env bash
# Runs a script on GitHub's machines and shows what it printed. For everything that takes longer than about a minute.
#   scripts/remote.sh <script>       from inside your work folder, changes that are not committed included
# The script starts in the root of a copy of your files. Needs .github/workflows/remote.yml on main.
# If the repo is public, the files and the log are public too. If it is private, the minutes are limited and may cost money.
# Exit: 0 the script ended well, 1 it did not, 2 refused, 3 no answer.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
# shellcheck disable=SC2015
[ $# = 1 ] && [ -f "$1" ] || die 2 "usage: scripts/remote.sh <script>"
need git gh python3
script=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(git rev-parse --show-toplevel)"
find_repo
git fetch -q origin "+refs/heads/$MAIN:refs/remotes/origin/$MAIN" || die 3 "cannot reach origin."
[ -z "$(git ls-files -u)" ] || die 2 "a clash is not settled yet."
git rev-parse -q --verify "origin/$MAIN:.github/workflows/remote.yml" >/dev/null || die 2 "there is no .github/workflows/remote.yml on $MAIN. See docs/addons/GITHUB.md."
python3 -I scripts/lint_project.py --secrets "$script" || die 2 "nothing was sent. Take the secret out first."
# One branch for each pair of work folder and script, used again next time, so that nothing has to be deleted.
clean() { printf '%s' "$1" | tr -c 'A-Za-z0-9\n' '-'; }
branch="${KIT_PREFIX:-claude/}run-$(clean "$(basename "$PWD")")-$(clean "$(basename "$script")")"

tmp=$(mktemp -d); trap 'rm -f "$tmp/index"; rmdir "$tmp" 2>/dev/null || true' EXIT
export GIT_INDEX_FILE="$tmp/index"      # a list of files of its own: your own staging is not touched
git read-tree HEAD; git add -A
blob=$(git hash-object -w "$script"); git update-index --add --cacheinfo "100755,$blob,.remote-run.sh"
flow=$(git rev-parse "origin/$MAIN:.github/workflows/remote.yml")
git update-index --add --cacheinfo "100644,$flow,.github/workflows/remote.yml"
tree=$(git write-tree); unset GIT_INDEX_FILE
old=$(git ls-remote origin "refs/heads/$branch" | cut -f1)
if [ -n "$old" ]; then
  git fetch -q origin "$old"
  sha=$(git commit-tree "$tree" -p HEAD -p "$old" -m "Throwaway run")
else sha=$(git commit-tree "$tree" -p HEAD -m "Throwaway run"); fi
git push -q origin "$sha:refs/heads/$branch" || die 3 "the push was refused. Is the same script already running from this folder?"
say "running on $branch"
CHECK=remote; code=0; wait_check "$sha" || code=$?
[ $code != 3 ] || no_answer "$sha"
job=$(gh api "repos/$REPO/commits/$sha/check-runs" --jq '[.check_runs[] | select(.name == "remote")][0].id')
log=$(mktemp "${TMPDIR:-/tmp}/remote-log.XXXXXX")
gh api "repos/$REPO/actions/jobs/$job/logs" 2>/dev/null | LC_ALL=C sed -E 's/^[0-9TZ:.-]+ //' | LC_ALL=C sed -n '/^REMOTE-BEGIN/,/^REMOTE-END/p' > "$log" || say "the log could not be read"
tail -n "${KIT_LOG_LINES:-100}" "$log"; say "the whole log: $log"
exit $code
