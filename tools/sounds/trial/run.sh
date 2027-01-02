#!/usr/bin/env bash
# The trial of paid sounds (T-277), with the packages of the art jobs, whose ledger, purse and client it uses.
#   tools/sounds/trial/run.sh list | look | buy <cue> <model> | resume      tools/sounds/trial/run.sh --test
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
jobs=$here/../../art/jobs
export PYTHONDONTWRITEBYTECODE=1 PYTHONPATH="$jobs:$here"
python=$("$jobs/run.sh" --python)
if [ "${1:-}" = --test ]; then cd "$here"; exec "$python" -m unittest discover -v -s tests; fi
exec "$python" "$here/buy.py" "$@"
