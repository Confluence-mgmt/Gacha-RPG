#!/usr/bin/env bash
# Runs the art tools with their own pinned packages. The first run makes the environment, about 10 seconds.
#   tools/art/post/run.sh run <unit folder> --out <folder>     see README.md
#   tools/art/post/run.sh --cutouts [--write | --looked <name>]  nothing looks cut out and glued on: cutouts.py (T-265). Needs Git LFS
#   tools/art/post/run.sh --test [test name]                   the tests: every test_*.py in tests/, found by itself (every.py)
#   tools/art/post/run.sh --test-pictures                      those in tests/pictures/, which need the pictures of Git LFS: in the full check the part "pictures"
# The environment lives outside the project, one for each version of requirements.txt. ffmpeg need not be installed:
# the OpenCV package brings its own reader for video.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
export PYTHONDONTWRITEBYTECODE=1 PIP_DISABLE_PIP_VERSION_CHECK=1
key=$( { cat "$here/requirements.txt"; python3 -c 'import sys; print(sys.version, sys.prefix)'; } | python3 -c 'import hashlib,sys; print(hashlib.sha256(sys.stdin.buffer.read()).hexdigest()[:16])')
root="${ART_POST_CACHE:-${XDG_CACHE_HOME:-$HOME/.cache}/gacha-rpg-art-post}"
venv="$root/$key"
if [ ! -d "$venv" ]; then
  mkdir -p "$root"
  # Built beside its place, then moved in one step: two runs at once cannot see a half made one.
  new=$(mktemp -d "$root/new-XXXXXX")
  python3 -m venv "$new"
  "$new/bin/python" -m pip install -q --require-hashes --no-deps --only-binary :all: -r "$here/requirements.txt"
  "$new/bin/python" -c 'import cv2, numpy, PIL'
  python3 -c 'import os,sys
try: os.rename(sys.argv[1], sys.argv[2])
except OSError:
    if not os.path.isdir(sys.argv[2]): raise' "$new" "$venv"
fi
cd_to=$PWD
if [ "${1:-}" = --test ]; then
  shift
  cd "$here"
  [ $# = 0 ] || exec "$venv/bin/python" -m unittest -v "$@"
  exec "$venv/bin/python" every.py tests # it finds them by itself
fi
if [ "${1:-}" = --test-pictures ]; then cd "$here" && exec "$venv/bin/python" every.py tests/pictures; fi
if [ "${1:-}" = --cutouts ]; then shift; exec "$venv/bin/python" "$here/cutouts.py" "$@"; fi
cd "$cd_to" && PYTHONPATH="$here" exec "$venv/bin/python" -m artpost "$@"
