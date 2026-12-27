#!/usr/bin/env bash
# Runs the judges' tool with the pinned packages of the art jobs (same versions, same environment outside the project).
#   tools/art/judge/run.sh --help
#   tools/art/judge/run.sh --test [test name]
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
wants="$here/../jobs/requirements.txt"
export PYTHONDONTWRITEBYTECODE=1 PIP_DISABLE_PIP_VERSION_CHECK=1
key=$( { cat "$wants"; python3 -c 'import sys; print(sys.version, sys.prefix)'; } | python3 -c 'import hashlib,sys; print(hashlib.sha256(sys.stdin.buffer.read()).hexdigest()[:16])')
root="${ART_JOBS_CACHE:-${XDG_CACHE_HOME:-$HOME/.cache}/gacha-rpg-art-jobs}"
venv="$root/$key"
if [ ! -d "$venv" ]; then
  mkdir -p "$root"
  # Built beside its place, then moved in one step: two runs at once cannot see a half made one.
  new=$(mktemp -d "$root/new-XXXXXX")
  python3 -m venv "$new"
  "$new/bin/python" -m pip install -q --require-hashes --only-binary :all: -r "$wants"
  "$new/bin/python" -c 'import cv2, numpy, PIL'
  python3 -c 'import os,sys
try: os.rename(sys.argv[1], sys.argv[2])
except OSError:
    if not os.path.isdir(sys.argv[2]): raise' "$new" "$venv"
fi
if [ "${1:-}" = --test ]; then
  shift
  cd "$here" && exec "$venv/bin/python" -m unittest discover -v ${1:+-k "$1"}
fi
PYTHONPATH="$here" exec "$venv/bin/python" -m artjudge "$@"
