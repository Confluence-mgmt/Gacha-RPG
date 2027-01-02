#!/usr/bin/env bash
# Brings our own pictures that the tests look at (T-268). GitHub's checkout has only the notes of Git LFS in their place, and then a test that needs them
# is skipped or leaves without a word. Called by the part "pictures" alone, where all these tests run: 50-client.sh and 69-poses.sh.
# Nearly all of it comes from the cache (check.yml): Git LFS gives 10 GiB a month for everything, and all of these are 146 MB.
# Ends well only when each of them is really here.
set -euo pipefail
list=(
  'client/Assets/Art/UiKit/Resources/**'   # 43 MB: KitTests, GalleryTests, PaintedTests, TeamStripTests, FilledPagesTests
  'client/Assets/Art/Banners/Resources/**' # 49 MB: BannerArtTests
  'client/Assets/Art/Heroes/Resources/**'  # 28 MB: HeroArtTests, HeroRoomTests, FilledPagesTests
  'client/Assets/Art/Effects/Resources/**' # 12 MB: StagePictures, BorderTests
  'client/Assets/Art/Places/Resources/**'  # 8 MB: StagePictures
  'client/Assets/Art/Enemies/Resources/**' # 1 MB: StagePictures, WholeTests
  'client/Assets/Art/Units/u01/**'         # 2 MB: ShowcaseFilm, CameraPictures, StagePictures, WholeTests
  'client/Assets/Art/Units/*/atlas_0.png'  # 2 MB, and the rest less than 1: art-src/units/tests/test_poses.py, WholeTests
  'art-src/units/*/still/pixels/pixels.png'
  'art-src/units/*/poses/*.png'
  'art-src/units/u02/motion/*.png'         # test_motion.py
  'art-src/units/items/still/items_*/level-0-1/generated.png' # 9 MB, and the next 5: tools/art/post/tests/pictures
  'art-src/units/menu/still/signs_3/level-0-1/generated.png'
)
missing() { git ls-files -z -- "${list[@]/#/:(glob)}" | xargs -0 grep -laE --include='*.png' '^version https://git-lfs' || true; }
files=$(git ls-files -- "${list[@]/#/:(glob)}" | grep -c '\.png$' || true)
[ "$files" -gt 400 ] || { echo "pictures: only $files files fit the list in scripts/check.d/pictures.sh. Was a folder moved?"; exit 1; }
size() { { du -sm "$(git rev-parse --git-common-dir)/lfs" 2> /dev/null || echo 0; } | cut -f1; }
before=$(size)
if [ -n "$(missing)" ]; then
  git lfs install --local > /dev/null
  for try in 1 2 3; do
    git lfs pull --include "$(IFS=,; echo "${list[*]}")" && break
    echo "pictures: they did not come, try $try of 3"; sleep 5
  done
  [ -z "${GITHUB_ACTIONS:-}" ] || git lfs prune --recent > /dev/null # what is kept for the next run must not grow with each old version
fi
left=$(missing)
[ -z "$left" ] || { echo "pictures: Git LFS did not bring these:"; head -n 20 <<< "$left"; exit 1; }
echo "pictures: ok, $files files, $(($(size) - before)) MB of them fetched from Git LFS"
