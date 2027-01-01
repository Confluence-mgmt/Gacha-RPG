#!/usr/bin/env bash
# What is where, and what could get lost? Changes no work. The first thing to run after a limit, a crash or a restart.
#   scripts/status.sh
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
need git
top=$(git rev-parse --show-toplevel 2>/dev/null) || die 2 "there is no git repository here yet. First: git init -b $MAIN, then commit everything once."
cd "$top"
online=''; github=''; remote=''
if git remote get-url origin >/dev/null 2>&1; then remote=yes
  if git fetch -q origin '+refs/heads/*:refs/remotes/origin/*'; then online=yes; else say "origin cannot be reached. What follows may be old."; fi
  if command -v gh >/dev/null 2>&1; then find_repo; github=yes; fi
else say "there is no remote: all work is only on this machine"; fi

echo "== $MAIN"
if git rev-parse -q --verify "origin/$MAIN" >/dev/null; then
  at=$(git rev-parse "origin/$MAIN"); word='not asked'
  [ -z "$github" ] || word=$(check_state "$at" --main 2>/dev/null) || word='GitHub gives no answer'
  echo "  ${at:0:9} $(git log -1 --format=%s "$at") | check: $word"
elif git rev-parse -q --verify "$MAIN" >/dev/null; then echo "  $(git log -1 --format='%h %s' "$MAIN") | only here"
else echo "  there is no $MAIN yet"; fi

echo "== work folders"
git worktree list --porcelain | sed -n 's/^worktree //p' | while IFS= read -r dir; do
  if [ ! -d "$dir" ]; then echo "  GONE     $dir (the folder is not there any more)"; continue; fi
  branch=$(git -C "$dir" branch --show-current); open=$(git -C "$dir" status --porcelain | wc -l | tr -d ' ')
  if [ -z "$online$remote" ]; then   # no remote: only what is not committed, or on no branch, can get lost
    only=0; [ -n "$branch" ] || [ -n "$(git -C "$dir" for-each-ref --contains HEAD refs/heads)" ] || only=1
    mark=ok; if [ "$open" != 0 ] || [ "$only" != 0 ]; then mark=AT-RISK; fi
    printf '  %-8s %s [%s] files not committed: %s\n' "$mark" "$dir" "${branch:-no branch}" "$open"; continue
  fi
  only=$(git -C "$dir" rev-list --count HEAD --not --remotes 2>/dev/null || echo '?')
  mark=ok; if [ "$open" != 0 ] || [ "$only" != 0 ]; then mark=AT-RISK; fi
  printf '  %-8s %s [%s] files not committed: %s, commits not pushed: %s\n' "$mark" "$dir" "${branch:-no branch}" "$open" "$only"
done

if [ -n "$remote" ]; then echo "== branches with commits that are only on this machine"; fi
[ -z "$remote" ] || git for-each-ref --format='%(refname:short)' refs/heads | while IFS= read -r b; do
  only=$(git rev-list --count "refs/heads/$b" --not --remotes)
  [ "$only" = 0 ] || echo "  $b: $only"
done

if [ -n "$github" ] && [ -n "$online" ]; then
  echo "== open pull requests"
  if list=$(gh api "repos/$REPO/pulls?state=open&per_page=100" --jq '.[] | "\(.number) \(.head.sha) \(.base.ref) \(.head.ref)"' 2>/dev/null); then
    [ -n "$list" ] || echo "  none"
    while read -r n sha base ref; do
      [ -n "$n" ] || continue
      state=$(check_state "$sha" 2>/dev/null) || state='no answer'
      aim=''; [ "$base" = "$MAIN" ] || aim=" | AIMED AT $base, NOT AT $MAIN"
      echo "  #$n $ref at $sha | check: $state$aim"
    done <<< "$list"
  else echo "  GitHub gives no answer"; fi
fi
