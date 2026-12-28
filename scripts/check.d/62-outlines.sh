#!/usr/bin/env bash
# T-041: the 23 heroes as black shapes: range of the roster, briefs, and that the pictures are those of the code. Nothing but Python.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests? in' python3 -I -m unittest discover -s art-src/outlines/tests -v
