#!/usr/bin/env bash
# T-260: the drawings of his own of a hero who moves by code: size, ground, colors, edge; who has none plays as before. Needs numpy and Pillow, as tools/art/jobs pins them.
# It reads our own small pictures, three megabytes in all. GitHub's checkout has only their notes of Git LFS, so there they are fetched first.
set -euo pipefail
. scripts/check.d/lib.sh
small=(art-src/units/*/still/pixels/pixels.png art-src/units/*/poses/*.png client/Assets/Art/Units/*/atlas_0.png)
if grep -q '^version https://git-lfs' "${small[@]}"; then
  git lfs install --local > /dev/null
  for try in 1 2 3; do
    git lfs pull --include "$(IFS=,; echo "${small[*]}")" && break
    echo "check: the small pictures did not come, try $try of 3"; sleep 5
  done
fi
ran '^Ran [1-9][0-9]* tests? in' bash tools/motion/run.sh ../../art-src/units/tests/test_poses.py
