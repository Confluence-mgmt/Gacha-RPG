#!/usr/bin/env bash
# Which open branches would clash, with main and with each other, and in which files? Changes no branch and no work folder (ruling R65).
#   scripts/conflicts.sh               every open branch
#   scripts/conflicts.sh <branch...>   only these, by their names on origin
# Open is: not wholly in main, and with an open pull request or a commit of the last 12 hours (KIT_HOURS). The others are named too.
# Exit: 0 no clash, 1 at least one, 2 refused, 3 no answer.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
need git
need_new_git
cd "$(git rev-parse --show-toplevel)"
fetch_all
since=$(($(date +%s) - ${KIT_HOURS:-12} * 3600))
branches=() left=() clashes=0
if [ $# -gt 0 ]; then
  branches=("$@")
  for b in "$@"; do git rev-parse -q --verify "origin/$b^{commit}" >/dev/null || die 2 "origin has no branch '$b'"; done
else
  asked=''
  if command -v gh >/dev/null 2>&1; then
    find_repo
    asked=$(gh api --paginate "repos/$REPO/pulls?state=open&per_page=100" --jq '.[].head.ref' 2>/dev/null) || { asked=''; say "GitHub gives no answer, so only branches with a new commit are tried"; }
  fi
  while read -r at b; do
    case $b in '' | HEAD | "$MAIN" | claude/run-*) continue ;; esac # run-*: made by scripts/remote.sh, never joined
    if [ "$at" -ge "$since" ] || grep -qxF -- "$b" <<< "$asked"; then branches+=("$b"); else left+=("$b"); fi
  done < <(git for-each-ref --format='%(committerdate:unix) %(refname:lstrip=3)' --no-merged "origin/$MAIN" refs/remotes/origin)
fi
[ ${#left[@]} = 0 ] || say "not tried, because nothing happens there: ${left[*]}"

# try <a> <b>: git merge-tree ends with 0 for a clean join, 1 for a clash, anything else is a fault and no answer.
try() {
  local code=0 out
  out=$(git merge-tree --write-tree --name-only --no-messages "origin/$1" "origin/$2") || code=$?
  [ $code -le 1 ] || die 3 "git cannot try $1 with $2"
  [ $code = 1 ] || return 0
  clashes=$((clashes + 1))
  echo "CLASH $1 with $2"
  sed '1d;/^$/d;s/^/  /' <<< "$out"
}
n=${#branches[@]}
for ((i = 0; i < n; i++)); do
  try "${branches[i]}" "$MAIN"
  for ((j = i + 1; j < n; j++)); do try "${branches[i]}" "${branches[j]}"; done
done
say "$n branches, $clashes clashes"
[ $clashes = 0 ]
