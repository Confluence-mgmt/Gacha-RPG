#!/usr/bin/env bash
# Runs the art tools with their own pinned packages. The first run makes the environment, about 10 seconds.
#   tools/art/post/run.sh run <unit folder> --out <folder>     see README.md
#   tools/art/post/run.sh --cutouts [--write | --looked <name>]  nothing looks cut out and glued on: cutouts.py (T-265). Needs Git LFS
#   tools/art/post/run.sh --test [test name]                   the tests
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
  # Two at once, one core each: small pictures gain nothing from more, and the two would fight over them. Both reports are
  # shown whole, and one red one is enough.
  export OPENBLAS_NUM_THREADS=1 OPENCV_FOR_THREADS_NUM=1
  logs=$(mktemp -d); bad=0
  "$venv/bin/python" -m unittest -v tests.test_post tests.test_motion > "$logs/post" 2>&1 & one=$!
  "$venv/bin/python" -m unittest -v tests.test_limits tests.test_timing tests.test_poses tests.test_cutouts > "$logs/timing" 2>&1 & two=$!
  trap 'kill $one $two 2>/dev/null || true' INT TERM
  wait $one || bad=1
  wait $two || bad=1
  cat "$logs/post" "$logs/timing"; rm -r "$logs"
  exit $bad
fi
if [ "${1:-}" = --cutouts ]; then shift; exec "$venv/bin/python" "$here/cutouts.py" "$@"; fi
cd "$cd_to" && PYTHONPATH="$here" exec "$venv/bin/python" -m artpost "$@"
