# shellcheck shell=bash disable=SC2034,SC2016
# Shared by the scripts here. Not run on its own.
# Works with the old bash 3.2 of macOS. Settings, all optional:
#   KIT_REPO=owner/name   if it cannot be read from the address of "origin"
#   KIT_MAIN=main         the name of the main branch
#   KIT_CHECK=check       the name of the GitHub job that must be green
LIB=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
ME=$(basename "$0" .sh)
MAIN=${KIT_MAIN:-main}
CHECK=${KIT_CHECK:-check}
POLL=${KIT_POLL:-15}     # seconds between two looks
TRIES=${KIT_TRIES:-120}  # looks before giving up when there is no run at all: 30 minutes
FAR=${KIT_FAR:-480}      # looks while a run stands in the queue or runs: 2 hours
# The orchestrator's own notes. If only these moved on main, nothing has to be checked again. Read by scripts/proof.py too.
# docs/tickets/first-ten.md is none: tests read it.
NOTES='^(PROGRESS|QUESTIONS)\.md$|^docs/(LESSONS|RULINGS|VISION)\.md$|^docs/archive/|^docs/tickets/(README|T-[0-9]+[^/]*|_TEMPLATE|cloud-machines|picture-list|round-2-[a-z]+|test-loop)\.md$'

say() { echo "$ME: $*"; }
# die <exit code> <words>    1 = the check is red, 2 = refused, nothing was changed by this step, 3 = no answer
die() { local code=$1; shift; echo "$ME: $*" >&2; exit "$code"; }

need() {
  local tool
  for tool in "$@"; do
    command -v "$tool" >/dev/null 2>&1 || die 2 "'$tool' is missing on this machine. Install it first."
  done
}

# Joining without touching any work folder needs git 2.38 or newer.
need_new_git() {
  local v major minor
  v=$(git version | sed -E 's/^git version ([0-9]+\.[0-9]+).*/\1/')
  major=${v%%.*}; minor=${v#*.}
  if [ "$major" -lt 2 ] || { [ "$major" -eq 2 ] && [ "$minor" -lt 38 ]; }; then
    die 2 "git $v is too old. Version 2.38 or newer is needed."
  fi
}

# owner/name: the last two parts of the address of "origin", whatever stands before them.
find_repo() {
  local url
  if [ -n "${KIT_REPO:-}" ]; then REPO=$KIT_REPO
  else
    url=$(git remote get-url origin 2>/dev/null) || die 2 "this folder has no remote called origin."
    REPO=$(printf '%s\n' "$url" | sed -E 's#/+$##; s#\.git$##; s#^.*[/:]([^/:]+)/([^/]+)$#\1/\2#')
  fi
  [[ "$REPO" =~ ^[A-Za-z0-9._-]+/[A-Za-z0-9._-]+$ ]] || die 2 "cannot read owner/name from the address of origin. Set KIT_REPO=owner/name."
}

# Every branch, and the whole history: a hosted copy often has only main and only the last commit.
fetch_all() {
  if [ "$(git rev-parse --is-shallow-repository)" = true ]; then git fetch -q --unshallow origin; fi
  git fetch -q origin '+refs/heads/*:refs/remotes/origin/*' || die 3 "cannot reach origin."
}

# join <a> <b> <title>: a new commit with both parents, printed. Fails if git cannot join them cleanly.
join() {
  local tree
  tree=$(git merge-tree --write-tree "$1" "$2" 2>/dev/null) || return 1
  git commit-tree "$tree" -p "$1" -p "$2" -m "$3"
}
clash_files() { git merge-tree --write-tree --name-only --no-messages "$1" "$2" 2>/dev/null | sed '1d;/^$/d' || true; }

# Is <head> the approved commit, plus nothing but clean joins of main? Each join is made again here and compared,
# so an edit hidden inside a join is noticed too.
only_joins_after() {
  local approved=$1 c=$2 p1 p2 more tree
  while [ "$c" != "$approved" ]; do
    p1=''; p2=''; more=''
    read -r _ p1 p2 more < <(git rev-list --parents -n 1 "$c") || return 1
    [ -n "$p2" ] && [ -z "$more" ] || return 1
    git merge-base --is-ancestor "$p2" "origin/$MAIN" || return 1
    tree=$(git merge-tree --write-tree "$p1" "$p2" 2>/dev/null) || return 1
    [ "$tree" = "$(git rev-parse "$c^{tree}")" ] || return 1
    c=$p1
  done
}

# An approval names a commit, never a branch: a branch can move after the approval.
approved_commit() {
  [[ "$1" =~ ^[0-9a-f]{7,40}$ ]] || die 2 "'$1' is not a commit id. Give the exact commit the reviewer named, 7 to 40 characters."
  git rev-parse -q --verify "$1^{commit}" || die 2 "commit $1 is not known here. Was it pushed?"
}

# Reads change request <n> into PR_STATE PR_MERGED PR_DRAFT PR_BASE PR_BRANCH PR_HEAD PR_FROM.
read_pr() {
  local line
  [[ "$1" =~ ^[0-9]+$ ]] || die 2 "'$1' is not the number of a pull request."
  line=$(gh api "repos/$REPO/pulls/$1" --jq '[.state, (.merged|tostring), (.draft|tostring), .base.ref, .head.ref, .head.sha, (.head.repo.full_name // "gone")] | join(" ")') \
    || die 3 "GitHub gave no answer about #$1."
  read -r PR_STATE PR_MERGED PR_DRAFT PR_BASE PR_BRANCH PR_HEAD PR_FROM <<< "$line"
  [ -n "${PR_FROM:-}" ] || die 3 "GitHub's answer about #$1 makes no sense: $line"
}
# Stops unless #<n> may be merged with <approved commit>.
guard_pr() {
  [ "$PR_BASE" = "$MAIN" ] || die 2 "#$1 is aimed at '$PR_BASE', not at '$MAIN'. It would never reach $MAIN. Change its target, look at its files again, then merge."
  [ "$PR_STATE" = open ] || die 2 "#$1 is closed."
  [ "$PR_DRAFT" = false ] || die 2 "#$1 is still a draft."
  [ "$PR_FROM" = "$REPO" ] || die 2 "#$1 comes from somebody else's copy ($PR_FROM). The person decides about those."
  git cat-file -e "$PR_HEAD^{commit}" 2>/dev/null || die 3 "the newest commit of #$1 is not here yet. Try again in a minute."
  if ! only_joins_after "$2" "$PR_HEAD"; then
    git log --oneline "$PR_HEAD" --not "$2" "origin/$MAIN" >&2 || true
    die 2 "#$1 is at ${PR_HEAD:0:9}, but ${2:0:9} was approved. What came after it was reviewed by nobody. Have it reviewed, then name the new commit."
  fi
}

# check_state <commit> [--main]: green | red <job:id ...> | pending <how far> | lost | none. What counts as green: scripts/proof.py.
check_state() {
  if [ "$CHECK" = check ]; then python3 -I "$LIB/proof.py" state "$REPO" "$@"
  else python3 -I "$LIB/proof.py" state "$REPO" "$1" --job "$CHECK"; fi
}
# ask_check <commit> <branch>: starts the full check of the newest commit of a branch, once (T-256), and once more when GitHub lost the first.
# A push starts it only on main.
ask_check() {
  local flow runs tip
  flow=$(git show "$1:.github/workflows/check.yml" 2>/dev/null) || return 0
  grep '^  workflow_dispatch:' <<< "$flow" >/dev/null || return 0 # a branch from before T-256: its push has started it
  runs=$(gh api "repos/$REPO/actions/workflows/check.yml/runs?head_sha=$1&per_page=1" --jq .total_count) || die 3 "GitHub does not say whether ${1:0:9} has a check."
  if [ "$runs" != 0 ]; then
    [ "$runs" = 1 ] && [ "$(check_state "$1" 2>/dev/null)" = lost ] || return 0
    say "the check of ${1:0:9} was cancelled or lost. That says nothing about the change, so it is asked for once more"
  fi
  tip=$(git ls-remote origin "refs/heads/$2" | cut -f1)
  [ "$tip" = "$1" ] || die 2 "$2 is not at ${1:0:9} any more. Somebody pushed just now."
  gh api -X POST "repos/$REPO/actions/workflows/check.yml/dispatches" -f "ref=$2" >/dev/null || die 3 "GitHub did not start the check of ${1:0:9}."
}
# full_check <commit> <branch>: asks for it and waits. 0 green, 1 red, 3 no answer.
full_check() {
  local code=0
  ask_check "$1" "$2"; wait_check "$1" || code=$?
  if [ $code = 3 ] && [ "$STATE" = lost ]; then say_cut "$1"; code=0; ask_check "$1" "$2"; wait_check "$1" || code=$?; fi
  return $code
}
# say_cut <commit>: a part that ran into GitHub's 15 minutes is no test that fails, and nobody has to look for one.
say_cut() {
  local part
  while read -r part; do
    [ -z "$part" ] || say "$part of ${1:0:9} was cut off at 15 minutes, before it ended. That is no test that fails: the part is too slow, see scripts/check.d/times.txt."
  done < <(python3 -I "$LIB/proof.py" cut "$REPO" "$1" 2>/dev/null || true)
}
# GitHub starts no check for a push whose newest commit says one of these. Main must never have one.
# https://docs.github.com/en/actions/how-tos/manage-workflow-runs/skip-workflow-runs
no_skip_words() {
  ! grep -iE '\[(skip ci|ci skip|no ci|skip actions|actions skip)\]|skip-checks' <<< "$1" >/dev/null || die 2 "with these words GitHub would leave out the check of $MAIN: $1"
}
# wait_check <commit> [--main]: 0 green, 1 red, 3 no answer. STATE holds the last word. What stands in GitHub's queue is waited for.
wait_check() {
  local i told='' lost=0
  STATE=none
  for ((i = 0; i < FAR; i++)); do
    STATE=$(check_state "$@" 2>/dev/null) || STATE=unreachable
    case "$STATE" in green) return 0 ;; red*) return 1 ;; pending*) ;;
      lost) lost=$((lost + 1)); [ $lost -lt 5 ] || return 3 ;; # a new run needs a moment until GitHub shows it
      *) [ "$i" -lt "$TRIES" ] || return 3 ;; esac
    if [ "$STATE" != "$told" ] && [ $((i % 40)) = 39 ]; then say "${1:0:9}: $STATE"; told=$STATE; fi # seldom: each line is read
    sleep "$POLL"
  done
  return 3
}
# no_answer <commit>: says why there may be none.
no_answer() {
  case "$STATE" in
    pending*) die 3 "${1:0:9} is still in the queue: ${STATE#pending }. Nothing is wrong, GitHub has no free machine. Run this again, it goes on waiting." ;;
    lost) say_cut "$1"; die 3 "the check of ${1:0:9} was cancelled or lost, more than once or by a newer one. It is neither red nor green. Look at GitHub, then run this again." ;;
    *) die 3 "no result for ${1:0:9} (last word: $STATE). Is .github/workflows/check.yml on the branch, with a job called '$CHECK'?" ;;
  esac
}
# show_log <red ...>: the telling lines of each red job, and where its whole log is.
show_log() {
  local job log
  # shellcheck source=scripts/short.sh
  . "$LIB/short.sh" # only here: unity-state.sh is tested with this file alone beside it
  for job in ${1#red }; do
    echo "--- ${job%:*}"; log=$(log_file "job-${job##*:}")
    { gh api "repos/$REPO/actions/jobs/${job##*:}/logs" 2>/dev/null || echo "(no log)"; } |
      LC_ALL=C sed -E 's/^[0-9TZ:.-]+ //' | grep -v '^##\[' > "$log" || true
    short_red "$log"
  done
}
