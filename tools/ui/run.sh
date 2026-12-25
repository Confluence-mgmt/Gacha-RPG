#!/usr/bin/env bash
# Measures the captures of a screen. What it wants and what it says: README.md beside this file.
#   tools/ui/run.sh check <folder>...              a screen, one capture of it, or a folder with several screens
#   tools/ui/run.sh judge <screen> <new folder>    the folder for the fresh judge
#   tools/ui/run.sh --test [test name]
#   tools/ui/run.sh --fonts [how many] [seed]      1,000 honest and 1,000 faint texts in our two candidate fonts. Fetches the fonts
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
export PYTHONDONTWRITEBYTECODE=1 PIP_DISABLE_PIP_VERSION_CHECK=1
key=$( { cat "$here/requirements.txt"; python3 -c 'import sys; print(sys.version, sys.prefix)'; } | python3 -c 'import hashlib,sys; print(hashlib.sha256(sys.stdin.buffer.read()).hexdigest()[:16])')
root="${UI_TOOLS_CACHE:-${XDG_CACHE_HOME:-$HOME/.cache}/gacha-rpg-ui}"
venv="$root/$key"
if [ ! -d "$venv" ]; then
  mkdir -p "$root"
  # Built beside its place, then moved in one step: two runs at once cannot see a half made one.
  new=$(mktemp -d "$root/new-XXXXXX")
  python3 -m venv "$new"
  "$new/bin/python" -m pip install -q --require-hashes --only-binary :all: -r "$here/requirements.txt"
  "$new/bin/python" -c 'import numpy, PIL'
  python3 -c 'import os,sys
try: os.rename(sys.argv[1], sys.argv[2])
except OSError:
    if not os.path.isdir(sys.argv[2]): raise' "$new" "$venv"
fi
if [ "${1:-}" = --test ]; then
  shift
  cd "$here" && exec "$venv/bin/python" -m unittest discover -v ${1:+-k "$1"}
fi
if [ "${1:-}" = --fonts ]; then exec "$venv/bin/python" "$here/tests/fonts.py" "$root/fonts" "${2:-1000}" "${3:-54}"; fi
PYTHONPATH="$here" exec "$venv/bin/python" -m uicheck "$@"
