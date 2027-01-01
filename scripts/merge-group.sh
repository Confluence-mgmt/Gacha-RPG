#!/usr/bin/env bash
# The merge train: several approved pull requests go into main together, with one full check of exactly the joined files.
#   scripts/merge-group.sh <short name> <number>:<approved commit> <number>:<approved commit> ...      two to six, best three or more
# They go in from left to right. GitHub then marks each of them as merged. No work folder is touched.
# Red? It says which parts, and which changes touch them, and tries each half alone under a new name, until the guilty one is out. The good ones
# go in. What was red once is never checked again in the hope of green. This can take hours: run it in the background.
# Exit: 0 all are on main, 1 at least one was left out because it is red, 2 refused, 3 no answer, 4 main itself is not green: the train stops.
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
landed=''; guilty=''; reds=''
trap '[ -z "$landed$guilty" ] || say "so far on $MAIN:${landed:- none}. Left out as red:${guilty:- none}"' EXIT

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
    n=${1%%:*}; bash "$here/merge-pr.sh" "$n" "${1#*:}" || code=$?
    case $code in 0 | 1 | 4) ;; *) exit $code ;; esac
    if [ $code = 1 ]; then read_pr "$n"; fetch_all; reds="$reds $PR_HEAD"; fi
  else
    branch="${KIT_PREFIX:-claude/}group-$name"
    if git rev-parse -q --verify "origin/$branch" >/dev/null; then die 2 "the branch $branch is there already. Choose another name."; fi
    git push -q origin "$GROUP:refs/heads/$branch" || die 3 "could not push $branch."
    pr=$(gh api -X POST "repos/$REPO/pulls" -f "title=Group $name:${LIST%,}" -f "head=$branch" -f "base=$MAIN" \
      -f "body=Several changes, each approved at the commit named in the title, joined without a clash and checked together." --jq .number) \
      || die 3 "could not open the pull request for $branch."
    say "the group is #$pr:${LIST%,}"
    bash "$here/merge-pr.sh" "$pr" "$GROUP" || code=$?
    case $code in 0 | 1 | 4) ;; *) exit $code ;; esac
    if [ $code = 1 ]; then
      read_pr "$pr"; fetch_all; reds="$reds $PR_HEAD"
      if STATE=$(check_state "$PR_HEAD"); then who_touches "$STATE" "$@"; fi
      gh api -X PATCH "repos/$REPO/pulls/$pr" -f state=closed --jq .state >/dev/null || say "#$pr could not be closed. It is red and of no more use."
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
code=0; land "$name" "$@" || code=$?
trap - EXIT
[ $code = 0 ] || die 1 "on $MAIN:${landed:- none}. Left out, because what they are joined with is green without them and red with them:$guilty. Read their log, then repair. A test that fails now and then has a cause too."
say "done. On $MAIN:$landed"
