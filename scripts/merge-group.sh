#!/usr/bin/env bash
# Merges several approved pull requests together, with one check of the joined result.
#   scripts/merge-group.sh <short name> <number>:<approved commit> <number>:<approved commit> ...
# They go in from left to right. GitHub then marks each of them as merged. No work folder is touched.
# Exit: 0 done, 1 check red, 2 refused, 3 no answer.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
[ $# -ge 3 ] || die 2 "usage: scripts/merge-group.sh <short name> <number>:<approved commit> <number>:<approved commit> ..."
name=$1; shift
[[ "$name" =~ ^[a-z0-9-]+$ ]] || die 2 "the name may hold small letters, digits and dashes only."
need git gh; need_new_git
here=$(cd "$(dirname "$0")" && pwd)
cd "$(git rev-parse --show-toplevel)"
find_repo; fetch_all
branch="${KIT_PREFIX:-claude/}group-$name"
if git rev-parse -q --verify "origin/$branch" >/dev/null; then die 2 "the branch $branch is there already. Choose another name."; fi

group=$(git rev-parse "origin/$MAIN"); heads=''; list=''
for item in "$@"; do
  [[ "$item" =~ ^[0-9]+:[0-9a-f]{7,40}$ ]] || die 2 "'$item' is not <number>:<approved commit>."
  n=${item%%:*}; approved=$(approved_commit "${item#*:}")
  read_pr "$n"; guard_pr "$n" "$approved"
  if ! next=$(join "$group" "$PR_HEAD" "Join #$n ($PR_BRANCH)"); then
    clash_files "$group" "$PR_HEAD" >&2
    die 2 "#$n clashes with $MAIN or with one before it, in the files above. Nothing was pushed. Leave it out, or let one builder join them by hand."
  fi
  group=$next; heads="$heads $n:$PR_HEAD"; list="$list #$n at ${approved:0:9},"
done
git push -q origin "$group:refs/heads/$branch" || die 3 "could not push $branch."
pr=$(gh api -X POST "repos/$REPO/pulls" -f "title=Group $name:${list%,}" -f "head=$branch" -f "base=$MAIN" \
  -f "body=Several changes, each approved at the commit named in the title, joined without a clash and checked together." --jq .number) \
  || die 3 "could not open the pull request for $branch."
say "the group is #$pr:${list%,}"
code=0; bash "$here/merge-pr.sh" "$pr" "$group" || code=$?
if [ $code != 0 ]; then
  say "the group is not merged. If it is red, try half of it under a new name: that finds the one that breaks it."; exit $code
fi
fetch_all
for item in $heads; do
  git merge-base --is-ancestor "${item#*:}" "origin/$MAIN" || die 3 "#${item%%:*} is NOT on $MAIN. Look before you go on."
done
say "done. On $MAIN:${list%,}"
