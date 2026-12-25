#!/usr/bin/env bash
# The art tools of T-027 and T-037: cut out, retime, check, pack. run.sh makes their Python environment outside the project on the first run.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests? in' bash tools/art/post/run.sh --test
