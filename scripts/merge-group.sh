#!/usr/bin/env bash
# The merge train: several approved pull requests go into main together, with one full check of exactly the joined files.
#   scripts/merge-group.sh <short name> <number>:<approved commit> <number>:<approved commit> ...      two to six, best three or more
# First it joins all of them here and looks for under three minutes at what most often turns red by that (scripts/early.sh). Red there: nothing is asked
# of GitHub, and the train stops with the name of the test (T-268).
# They go in from left to right. GitHub then marks each of them as merged. No work folder is touched.
# Red? It says which parts, and which changes touch them, and tries each half alone under a new name, until the guilty one is out. The good ones
# go in. What was red once is never checked again in the hope of green. This can take hours: run it in the background.
# Stop it with a plain kill, or Ctrl-C: it takes the half that waits for its check, and that one's pull request, along. Only what is on main stays there.
# Exit: 0 all are on main, 1 at least one was left out because it is red, 2 refused, 3 no answer, 4 main itself is not green: the train stops,
# 130 or 143 somebody stopped it.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
[ $# -ge 3 ] && [ $# -le 7 ] || die 2 "usage: scripts/merge-group.sh <short name> <number>:<approved commit> <number>:<approved commit> ...   two to six of them"
name=$1; shift
[[ "$name" =~ ^[a-z0-9-]+$ ]] || die 2 "the name may hold small letters, digits and dashes only."
need git gh python3; need_new_git
here=$LIB
cd "$(git rev-parse --show-toplevel)"
find_repo; fetch_all
landed=''; guilty=''; reds=''; child=''; own=''; copy=''
# An older train was stopped on 1 January 2027, and its half went on alone and moved main under the next one (T-268). So nothing of it may outlive it:
# neither the script that waits for a half, nor a pull request that only this train has opened.
kill_tree() { local one; for one in $(pgrep -P "$1" || true); do kill_tree "$one"; done; kill "$1" 2>/dev/null || true; }
ended() {
  local code=$1
  trap - EXIT; trap '' TERM INT HUP
  if [ -n "$child" ]; then kill_tree "$child"; wait "$child" 2>/dev/null || true; fi
  if [ -n "$copy" ]; then drop_copy; fi
  if [ -n "$own" ]; then
    if [ "$code" = 3 ]; then say "#$own, the group of this train, stays open. If it only waits: scripts/merge-pr.sh $own <its newest commit> goes on. Else close it."
    else close_own "the train is stopped"; fi
  fi
  [ -z "$landed$guilty" ] || say "so far on $MAIN:${landed:- none}. Left out as red:${guilty:- none}"
  exit "$code"
}
close_own() { # <why>
  if [ "$(gh api "repos/$REPO/pulls/$own" --jq .merged 2>/dev/null)" = true ]; then say "#$own is on $MAIN already."
  elif gh api -X PATCH "repos/$REPO/pulls/$own" -f state=closed --jq .state >/dev/null; then say "#$own is closed: $1."
  else say "#$own could not be closed. Close it by hand: $1."; fi
  own=''
}
drop_copy() { git worktree remove --force "$copy/joined" 2>/dev/null || true; rm -rf "$copy"; copy=''; }
trap 'ended $?' EXIT
trap 'ended 143' TERM HUP
trap 'ended 130' INT
# run <command...>: bash hears that it is stopped only when no command is in front of it. So this waits for one behind it.
run() {
  local code=0
  "$@" & child=$!
  wait "$child" || code=$?
  child=''
  return $code
}

# A fault here costs players their things or breaks every later check, so such a change has a green full check of its own before its review.
RISKY='^server/Game\.Server/(Wallet|Summon|DirectPulls|Account|Link|LoginDesk|Privacy|Purchase|Refunds|Selling|Store|Packs|Shops|Migrations|Data)|^(shared|sim|scripts|\.github)/'
files_of() { git diff --no-renames --name-only "origin/$MAIN...$1"; } # of one change
seen=' '
for item in "$@"; do
  [[ "$item" =~ ^[0-9]+:[0-9a-f]{7,40}$ ]] || die 2 "'$item' is not <number>:<approved commit>."
  n=${item%%:*}; approved=$(approved_commit "${item#*:}")
  case "$seen" in *" $n "*) die 2 "#$n is named twice." ;; esac; seen="$seen$n "
  read_pr "$n"; guard_pr "$n" "$approved"
  risky=$(files_of "$approved" | grep -E "$RISKY" | head -n 1 || true)
  if [ -n "$risky" ]; then
    state=$(check_state "$approved") || die 3 "GitHub does not say how the check of #$n ended."
    [ "$state" = green ] || die 2 "#$n touches $risky, and ${approved:0:9} has no green full check of its own ($state). Its builder runs scripts/ci.sh first."
  fi
done

# joined <items>: puts them together on main as it is now. Sets GROUP, HEADS and LIST.
joined() {
  local item n approved next
  GROUP=$(git rev-parse "origin/$MAIN"); HEADS=''; LIST=''
  for item in "$@"; do
    n=${item%%:*}; approved=$(approved_commit "${item#*:}") || exit $?
    read_pr "$n"; guard_pr "$n" "$approved"
    if ! next=$(join "$GROUP" "$PR_HEAD" "Join #$n ($PR_BRANCH)"); then
      clash_files "$GROUP" "$PR_HEAD" >&2
      die 2 "#$n clashes with $MAIN or with one before it, in the files above. Nothing of this group was pushed. Leave it out, or let one builder join them by hand."
    fi
    GROUP=$next; HEADS="$HEADS $n:$PR_HEAD"; LIST="$LIST #$n at ${approved:0:9},"
  done
}
# Were the same files red before? Notes do not count.
known_red() {
  local red
  for red in $reds; do [ -n "$(git diff --no-renames --name-only "$red" "$1" | grep -vE "$NOTES" || true)" ] || return 0; done
  return 1
}
# reads <part>: the folders it looks at most. Only a hint for people, it decides nothing.
reads() {
  case "$1" in
    part-server-*) echo '^(server|shared|sim|config)/' ;;
    part-client-*) echo '^(client|server|shared|sim|config|strings|tools/economy)/' ;;
    part-art) echo '^(tools/art|tools/motion|art-src|docs)/' ;;
    part-config | part-balance) echo '^(shared|sim|config|tools/balance|tools/validator)/' ;;
    part-tools) echo '^(tools|art-src|server|client|sim|config)/' ;;
    *) echo '.' ;;
  esac
}
who_touches() { # <red ...> <items>
  local part item hits
  local red=$1; shift
  for part in ${red#red }; do
    part=${part%:*}; hits=''
    [ "$part" != check ] || continue
    for item in "$@"; do
      if files_of "${item#*:}" | grep -E "$(reads "$part")" >/dev/null; then hits="$hits #${item%%:*}"; fi
    done
    say "red: $part. Changes that touch what it reads:${hits:- none of them}"
  done
}

# land <name> <items>: 0 all are on main, 1 at least one is guilty. Anything else ends the script.
land() {
  local name=$1 branch pr half item n code=0 bad=0; shift
  joined "$@"
  if known_red "$GROUP"; then say "$name:${LIST%,}: the same files were red before, so they are not checked again"; code=1
  elif [ $# = 1 ]; then
    n=${1%%:*}; run env KIT_TRAIN=$$ bash "$here/merge-pr.sh" "$n" "${1#*:}" || code=$?
    case $code in 0 | 1 | 4) ;; *) exit $code ;; esac
    if [ $code = 1 ]; then read_pr "$n"; fetch_all; reds="$reds $PR_HEAD"; fi
  else
    branch="${KIT_PREFIX:-claude/}group-$name"
    if git rev-parse -q --verify "origin/$branch" >/dev/null; then die 2 "the branch $branch is there already. Choose another name."; fi
    git push -q origin "$GROUP:refs/heads/$branch" || die 3 "could not push $branch."
    own=$(gh api -X POST "repos/$REPO/pulls" -f "title=Group $name:${LIST%,}" -f "head=$branch" -f "base=$MAIN" \
      -f "body=Several changes, each approved at the commit named in the title, joined without a clash and checked together." --jq .number) \
      || die 3 "could not open the pull request for $branch."
    pr=$own # straight into "own": who stops the train just now is heard right after this line
    say "the group is #$pr:${LIST%,}"
    run env KIT_TRAIN=$$ KIT_OWN="$pr" bash "$here/merge-pr.sh" "$pr" "$GROUP" || code=$?
    case $code in 0 | 4) own='' ;; 1) ;; *) exit $code ;; esac
    if [ $code = 1 ]; then
      read_pr "$pr"; fetch_all; reds="$reds $PR_HEAD"
      if STATE=$(check_state "$PR_HEAD"); then who_touches "$STATE" "$@"; fi
      close_own "it is red and of no more use"
    fi
  fi
  if [ $code = 0 ] || [ $code = 4 ]; then
    fetch_all
    for item in $HEADS; do
      git merge-base --is-ancestor "${item#*:}" "origin/$MAIN" || die 3 "#${item%%:*} is NOT on $MAIN. Look before you go on."
      landed="$landed #${item%%:*}"
    done
    [ $code = 0 ] || die 4 "the train stops: $MAIN is not green with$landed on it. Repairing $MAIN is the first job now."
    return 0
  fi
  if [ $# = 1 ]; then guilty="$guilty #${1%%:*}"; return 1; fi
  half=$((($# + 1) / 2))
  land "$name-a" "${@:1:half}" || bad=1
  fetch_all
  land "$name-b" "${@:half+1}" || bad=1
  return $bad
}

# The early look, at all of them together. What of it is red would be red in the long check too, ten minutes and 20 machines later.
joined "$@"
if git cat-file -e "$GROUP:scripts/early.sh" 2>/dev/null; then
  copy=$(mktemp -d)
  GIT_LFS_SKIP_SMUDGE=1 git worktree add -q --detach "$copy/joined" "$GROUP" || die 3 "no copy of the joined files could be made."
  say "a first look at all of them joined, before the long check"
  code=0; run bash "$copy/joined/scripts/early.sh" || code=$?
  drop_copy
  case $code in
    0) ;;
    1) die 1 "the train stops before the long check: joined, they are red in what is named above. No pull request was opened, nothing was asked of GitHub, and nothing is on $MAIN." ;;
    *) die 3 "the early look could not run ($code). That says nothing about the changes." ;;
  esac
else say "these files have no scripts/early.sh, so there is no early look"; fi

code=0; land "$name" "$@" || code=$?
trap - EXIT TERM HUP INT
[ $code = 0 ] || die 1 "on $MAIN:${landed:- none}. Left out, because what they are joined with is green without them and red with them:$guilty. Read their log, then repair. A test that fails now and then has a cause too."
say "done. On $MAIN:$landed"
