#!/usr/bin/env bash
# T-260: the drawings of his own of a hero who moves by code: size, ground, colors, edge; who has none plays as before. Needs numpy and Pillow, as tools/art/jobs pins them.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^Ran [1-9][0-9]* tests? in' bash tools/motion/run.sh ../../art-src/units/tests/test_poses.py
