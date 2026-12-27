#!/usr/bin/env bash
# The motion tools (T-155): same pictures twice, and the limits of R87 and R91 are measured. run.sh makes their Python environment on the first run.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests? in' bash tools/motion/run.sh --test
