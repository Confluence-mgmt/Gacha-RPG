#!/usr/bin/env bash
# T-172: planted faults, script checks, parts and the exam of the judges. Without the paid pictures: they are in Git LFS.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests? in' bash tools/art/judge/run.sh --test
