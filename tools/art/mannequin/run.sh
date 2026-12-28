#!/usr/bin/env bash
# The mannequin: a posed grey body out of a small text file. See README.md.
#   tools/art/mannequin/run.sh check poses/u01_arts.json            the numbers, no Blender needed
#   tools/art/mannequin/run.sh draw poses/u01_arts.json --out <picture.png> [--size 700]
#   tools/art/mannequin/run.sh --test [test name]
# Its Python environments live outside the project. Blender (430 MB) comes only with the first "draw".
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
export PYTHONDONTWRITEBYTECODE=1 PIP_DISABLE_PIP_VERSION_CHECK=1 OPENBLAS_NUM_THREADS=1
root="${MANNEQUIN_CACHE:-${XDG_CACHE_HOME:-$HOME/.cache}/gacha-rpg-mannequin}"
made() { # made <requirements file> <python>: prints the environment, builds it on the first run
  local key venv new
  key=$( { cat "$here/$1"; "$2" -c 'import sys; print(sys.version, sys.prefix)'; } | "$2" -c 'import hashlib,sys; print(hashlib.sha256(sys.stdin.buffer.read()).hexdigest()[:16])')
  venv="$root/${1%.txt}-$key"
  if [ ! -d "$venv" ]; then
    mkdir -p "$root"
    new=$(mktemp -d "$root/new-XXXXXX") # moved in one step, so two runs at once never see a half made one
    "$2" -m venv "$new"
    "$new/bin/python" -m pip install -q --require-hashes --no-deps --only-binary :all: -r "$here/$1" >&2
    "$2" -c 'import os,sys
try: os.rename(sys.argv[1], sys.argv[2])
except OSError:
    if not os.path.isdir(sys.argv[2]): raise' "$new" "$venv"
  fi
  echo "$venv/bin/python"
}
blender() {
  local py; py=$(command -v python3.13 || true)
  [ -n "$py" ] || { echo "mannequin: drawing needs Python 3.13, Blender's package is made for no other" >&2; exit 2; }
  made requirements-blender.txt "$py"
}
python=$(made requirements.txt "$(command -v python3)")
case "${1:-}" in
  --test)
    shift; cd "$here"
    # Blender is large, so the normal check leaves the tests that draw out and says so. MANNEQUIN_BLENDER=1 runs them.
    if [ "${MANNEQUIN_BLENDER:-0}" = 1 ]; then MANNEQUIN_PYTHON=$(blender); export MANNEQUIN_PYTHON; fi
    exec "$python" -m unittest discover -v ${1:+-k "$1"} ;;
  draw)
    b=$(blender); shift; PYTHONPATH="$here" exec "$python" -m mannequin draw --blender "$b" "$@" ;;
  *) PYTHONPATH="$here" exec "$python" -m mannequin "$@" ;;
esac
