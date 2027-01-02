#!/usr/bin/env bash
# T-260: the drawings of his own of a hero who moves by code: size, ground, colors, edge; who has none plays as before. Needs numpy and Pillow, as tools/art/jobs pins them.
# And what tools/motion can only see with the pictures themselves (T-268): in 60-art.sh these three tests have only the notes of Git LFS.
set -euo pipefail
. scripts/check.d/lib.sh
ran '^pictures: ok' bash scripts/check.d/pictures.sh
ran '^Ran [1-9][0-9]* tests? in' bash tools/motion/run.sh ../../art-src/units/tests/test_poses.py & poses=$!
ran '^Ran 3 tests in' bash tools/motion/run.sh tests/test_motion.py Motion.test_the_drawings_of_maren_are_the_mended_ones Motion.test_every_hand_of_maren_is_where_the_staff_is_held Motion.test_a_level_staff_carries_its_lantern & maren=$!
# T-261: what of tools/art/post looks at the real pictures: each painted item shows the thing it stands for, and no two are alike where they are smallest.
ran '^Ran [1-9][0-9]* tests? in' bash tools/art/post/run.sh --test-pictures & items=$!
code=0
for one in $poses $maren $items; do wait "$one" || code=1; done
exit $code
