# The enemies of the worlds

Four bodies serve all elements: hound, shield bearer, mage, knight. The captain is the knight with a crest (`crest.json`, drawn here).

1. `guide.py`: the size guides, one flat figure for each body on the grid of 256 (feet at 128, 232). Not bought.
2. `jobs.py`: the jobs for `tools/art/jobs/run.sh`, first the stand, then the sheets (R116, `docs/MOTION.md`, "Buying"). The first tries lie ready in `jobs/`. The pictures and their papers lie in `art-src/units/en_<body>/still/`.
3. `cut.py`: a sheet into single drawings, and those through `tools/art/post/run.sh grid` into `pixels/`.
4. `pack.py`: `pixels/` into the pictures of the app, in the lights of every element, and the measured numbers for the tests.

What was bought is crimson with orange light. `pack.py` turns those two hues for each element and leaves steel, grey cloth, gold and outlines alone, so a new drawing keeps to these colors.
