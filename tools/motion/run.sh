#!/usr/bin/env bash
# Runs a motion tool with its own pinned packages: tools/motion/run.sh <tool.py> ...      tools/motion/run.sh --test
# The first run makes the environment outside the project. film.sh needs ffmpeg as well. See README.md.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
export PYTHONDONTWRITEBYTECODE=1 PIP_DISABLE_PIP_VERSION_CHECK=1 OPENBLAS_NUM_THREADS=1
key=$( { cat "$here/requirements.txt"; python3 -c 'import sys; print(sys.version, sys.prefix)'; } | python3 -c 'import hashlib,sys; print(hashlib.sha256(sys.stdin.buffer.read()).hexdigest()[:16])')
root="${ART_POST_CACHE:-${XDG_CACHE_HOME:-$HOME/.cache}/gacha-rpg-art-post}"
venv="$root/motion-$key"
if [ ! -d "$venv" ]; then
  mkdir -p "$root"
  new=$(mktemp -d "$root/new-XXXXXX") # moved in one step, so two runs at once never see a half made one
  python3 -m venv "$new"
  "$new/bin/python" -m pip install -q --require-hashes --no-deps --only-binary :all: -r "$here/requirements.txt"
  python3 -c 'import os,sys
try: os.rename(sys.argv[1], sys.argv[2])
except OSError:
    if not os.path.isdir(sys.argv[2]): raise' "$new" "$venv"
fi
if [ "${1:-}" = --test ]; then cd "$here"; exec "$venv/bin/python" -m unittest -v tests.test_motion; fi
tool=$1; shift
exec "$venv/bin/python" "$here/$tool" "$@"
