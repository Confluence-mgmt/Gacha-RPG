#!/usr/bin/env bash
# How did Unity's tests end for a commit on main? Changes nothing.
#   scripts/unity-state.sh [commit]     without one: main as it is now
# Prints "<state> | <more>". The states: not started, running, green, red, refused (Unity did not let us sign in: tell the person).
# Exit: 0 green, 1 any other state, 2 wrong question, 3 no answer.
set -euo pipefail
# shellcheck source=scripts/lib.sh
. "$(dirname "$0")/lib.sh"
[ $# -le 1 ] || die 2 "usage: scripts/unity-state.sh [commit]"
need git gh python3
cd "$(git rev-parse --show-toplevel)"
find_repo
git fetch -q origin "+refs/heads/$MAIN:refs/remotes/origin/$MAIN" || die 3 "cannot reach origin."
commit=$(git rev-parse "origin/$MAIN"); [ $# = 0 ] || commit=$(approved_commit "$1")
git merge-base --is-ancestor "$commit" "origin/$MAIN" || die 2 "${commit:0:9} is not on $MAIN. Unity runs only there: name the merge."
# Only what GitHub says counts here, not which run this machine could be in.
env -u GITHUB_RUN_ID -u GITHUB_RUN_ATTEMPT GITHUB_REPOSITORY="$REPO" python3 -I client/ci/sign_in.py state "$commit"
