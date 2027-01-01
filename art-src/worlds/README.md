# The enemies of the worlds

Four bodies serve all elements: hound, shield bearer, mage, knight. The captain is the knight with an ivory comb, which `pack.py` draws on the steel of his helmet; the short black crest he was bought with goes first.

1. `guide.py`: the size guides, one flat figure for each body on the grid of 256 (feet at 128, 232). Not bought.
2. `jobs.py`: the jobs for `tools/art/jobs/run.sh`, first the stand, then the sheets (R116, `docs/MOTION.md`, "Buying"). The first tries lie ready in `jobs/`. The pictures and their papers lie in `art-src/units/en_<body>/still/`.
3. `cut.py`: a sheet into single drawings, and those through `tools/art/post/run.sh grid` into `pixels/`. The stand first, then each pose with `--still <pixels of the stand>`: without it a long leap is centred on its lowest paw and refused as too big.
   How they lie: `sides` for the knight's `moves_a`, `rows` for all others. Sheet a of shield bearer, mage and knight holds wind-up and down, sheet b strike and struck. The mage floats: `--lift 12` for all but `down`.
4. `pack.py`: `pixels/` into the pictures of the app, in the lights of every element, and the measured numbers for the tests. By hand in it, for each drawing: `MOVED` (the tool centres a drawing with its weapon, the body has to stay over its feet), `HEADS` (neck and tilt: where the captain's comb begins and ends), `SINKS` (the beaten knight, who knelt nearly as high as he stands). It measures how far each body reaches without its weapon and with it, and where its head ends: `EnemyFigures.EdgesOf`, `WholeOf` and `RowsOf`, held against it by `EnemyFigureTests`.

`finished` in it takes the lines and flat areas as they were bought nearer to the heroes: lines in the color of what they go round, a lighter and a darker tone in each large area. It adds and takes no pixel of the outline.

What was bought is crimson with orange light. `pack.py` turns those two hues for each element and leaves steel, grey cloth, gold and outlines alone, so a new drawing keeps to these colors.

## A plan of the poses goes along with every sheet

The accepted stand is picture 1: who he is. A rough plan of both poses is picture 2: how he stands. Words alone gave the hound a crouch that looked like his stand, the same words with a plan gave a deep one at the first try. So for each sheet:

- The seller copies every form of a guide, a mistake too: a loose triangle becomes a tooth or a horn, a lump stays a lump. No points that are not meant, no glow, hands as closed fists. What glows is made by code.
- A weapon has in every pose the length and width it has in the accepted still. The knight's steel: 86 cells long and 15 wide in `stand_joined`, 85 to 87 and 14 to 15 in his four poses, measured along its own axis. If it does not fit, change the pose: the app's cell has 120 cells to each side of the feet and 180 above the ground.
- Draw the plan in `guide.py` (as `hound_moves_a`), at the size and place on the picture where the drawing shall be.
- Every limb is one outline that tapers, from the shoulder or hip to paw, hand or foot. The seller copies the shapes he sees: from tubes with ball joints he makes tubes with ball joints. That holds for the guide of a stand too.
- Look at the outline alone: a pose must differ from the stand without its colors.
- Record it (`tools/art/jobs/run.sh still`, name `guide_<sheet>`), enter it in `PLANS` in `jobs.py`, and let the words say the same as the plan.
- A refused picture never goes along.

## The knight, joined

`join.py` takes the helmet of the knight's first stand and all else of the second, on the grid of 8. `art-src/units/en_knight/still/stand_joined_2/` names both and the script, so the tool lets it go along to a purchase.
