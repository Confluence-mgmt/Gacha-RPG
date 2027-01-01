#!/usr/bin/env bash
# Merges one approved pull request into main, and only the commit that was approved.
#   scripts/merge-pr.sh <number> <approved commit>
# It joins main as it is NOW into the branch, waits for the check of that joined state, and does both again if main moved
# meanwhile. It keeps the history (no squash) and says "done" only when the result is really on main.
# Exit: 0 done, 1 check red and NOT merged, 2 refused, 3 no answer, 4 merged, but main itself is red or has no answer: stop everything else.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
[ $# = 2 ] || die 2 "usage: scripts/merge-pr.sh <number> <approved commit>"
n=$1; need git gh python3; need_new_git
cd "$(git rev-parse --show-toplevel)"
find_repo; fetch_all; approved=$(approved_commit "$2")

read_pr "$n"
if [ "$PR_MERGED" = true ]; then
  if git merge-base --is-ancestor "$approved" "origin/$MAIN"; then say "#$n was merged before, and ${approved:0:9} is on $MAIN."; exit 0; fi
  die 2 "#$n says merged, but ${approved:0:9} is NOT on $MAIN. It went into '$PR_BASE'. Open a new pull request aimed at $MAIN."
fi

# Files that main has and the branch lacks, notes left out. Without --no-renames git says only the new name of a file that moved, and that may be a note.
lacks() { git diff --no-renames --name-only "$1...origin/$MAIN" | grep -vE "$NOTES" || true; }

# merge-group.sh says which train asks (T-268). Is that one gone, even by a hard kill that it could not hear, then nobody wants this merge any more.
train_goes_on() {
  [ -n "${KIT_TRAIN:-}" ] && ! kill -0 "$KIT_TRAIN" 2>/dev/null || return 0
  [ "${KIT_OWN:-}" != "$n" ] || gh api -X PATCH "repos/$REPO/pulls/$n" -f state=closed --jq .state >/dev/null || true
  die 2 "the train that wanted #$n is stopped. Not merged."
}

for _ in 1 2 3 4; do
  train_goes_on
  read_pr "$n"; fetch_all; guard_pr "$n" "$approved"
  head=$PR_HEAD
  if [ -n "$(lacks "$head")" ]; then
    now=$(git rev-parse "origin/$MAIN")
    if ! new=$(join "$head" "$now" "Join $MAIN into $PR_BRANCH"); then
      clash_files "$head" "$now" >&2
      die 2 "#$n clashes with $MAIN in the files above. A builder joins $MAIN by hand, then the places where they had to choose are reviewed."
    fi
    git push -q origin "$new:refs/heads/$PR_BRANCH" || die 2 "could not push the joined state. Did somebody push to $PR_BRANCH just now?"
    head=$new; say "#$n joined with $MAIN: ${head:0:9}"
  fi
  say "#$n waiting for the check of ${head:0:9}"
  code=0; full_check "$head" "$PR_BRANCH" || code=$?
  if [ $code = 1 ]; then show_log "$STATE"; die 1 "#$n is red at ${head:0:9}. Not merged."; fi
  [ $code = 0 ] || no_answer "$head"
  train_goes_on
  fetch_all
  if [ -n "$(lacks "$head")" ]; then say "$MAIN moved during the check. Joining and checking again."; continue; fi

  train_goes_on # once more: since the last look GitHub was asked twice, and that takes seconds
  # The title of the pull request stays out of the message: words in it could make GitHub leave out the check of main.
  merged=$(gh api -X PUT "repos/$REPO/pulls/$n/merge" -f merge_method=merge -f "sha=$head" \
    -f "commit_title=Merge pull request #$n from $PR_BRANCH" -f "commit_message=Approved ${approved:0:9}, checked ${head:0:9}." --jq .sha) || die 3 "GitHub refused the merge of #$n. Read its message above."
  fetch_all
  git merge-base --is-ancestor "$merged" "origin/$MAIN" 2>/dev/null || die 3 "GitHub says merged, but ${merged:0:9} is not on $MAIN. Look before you go on."
  if [ -n "$(git diff --no-renames --name-only "$head" "$merged" | grep -vE "$NOTES" || true)" ]; then
    say "something else reached $MAIN in the last second. Waiting for the check of $MAIN itself."
    wait_check "$merged" --main || die 4 "#$n IS on $MAIN, but the check of $MAIN is not green ($STATE). Repairing $MAIN is the first job now."
  fi
  say "done. #$n is on $MAIN as ${merged:0:9}. Its files:"
  git diff --name-only "$merged^1" "$merged" | sed 's/^/  /'
  exit 0
done
die 3 "$MAIN moved four times during the check. #$n is not merged. Merge waiting changes as one group: scripts/merge-group.sh"
