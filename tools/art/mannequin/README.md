# The mannequin

We pose the body, so hands, knees and eyes are right before a model paints over it. `docs/ART_NORTH_STAR.md`, steps 1 to 3.

![Kaeda: Arts, True Arts, Super Arts](pictures/kaeda.png)

Arts: she rests the sword, sure of herself. True Arts: like a knight, both hands on the grip, the sword struck down before her; the person chose this close cut on 27 December. Super Arts: the burning blade drawn back over her head, shoulders against hips, hair and coat follow its line.

```bash
tools/art/mannequin/run.sh check tools/art/mannequin/poses/u01_*.json    # the numbers, a second, no Blender
tools/art/mannequin/run.sh draw tools/art/mannequin/poses/u01_true.json --out /tmp/true.png   # 2048 pixels, about 5 minutes on 4 busy cores
tools/art/mannequin/run.sh --test                                        # runs in the normal check
MANNEQUIN_BLENDER=1 tools/art/mannequin/run.sh --test test_same_twice    # the test that draws, by hand
```

`draw` writes the picture, `_shape.png` (black, 120 pixels), `.pose.json` (the pose, byte for byte) and `.json`: `hero`, `step`, `picture` and `pose` (`name` and `sha256` of the file beside it), `sound`, `checks` with every number, and `arms`. That is the form `tools/art/jobs` reads before it buys. `arms` is left out when the arms cross, as in Super Arts, because then nobody could say which one is "left". It refuses a pose that fails a check; `--anyway` draws it to see why.
Drawing needs Python 3.13. The first time it fetches Blender (430 MB) and the body data to `~/.cache/gacha-rpg-mannequin`, both with pinned checksums.

## A pose file

One unit is ten centimetres. x goes to her left (right in the picture), y up, z to us. L and R are hers. Angles are degrees. A word that is not in `KNOWS` of `mannequin/files.py` (`camera.rol`) is refused, so a slip of the pen cannot pass unnoticed.

| Field | Means |
|---|---|
| `step`, `action`, `feeling` | For the person and the prompt |
| `camera` | `look` the point in the middle, `wide` the width seen there, `lens` in mm, `below` degrees from below, `roll` tilt |
| `hips`, `chest`, `head` | `turn`, `lean`, `side`. The chest counts from the hips, the head from the chest |
| `gaze` | `"us"` or a point. Both eyes are turned to it |
| `weapon` | `at` from the chest, `points` the way of the blade, `flat` the way its flat side looks. It is one straight line; the fists go to it, never it to the fists. `"leaves": "bottom"` lets the blade run out at the lower edge, but only for a pose named in `LEAVES` of `checks.py`: the True Arts of Kaeda |
| `hands` | Each hand has a `job`: `shaft` (`along` the grip), `handle` and `string` (`at`, `way`, `radius`), `fist` (`at`, `fingers`, `palm`), `hip` (`shift` moves it, `fingers` and `palm` turn it, `together` 0 is a closed hand and above .6 a fan, `cloth` is its distance from the skin). `thumb: "pommel"` for a sword held tip down. `elbow` swings the elbow out |
| `legs` | `front`, `out`, `turn`, `knee`. A knee below 0 would bend forward and is refused |
| `coat`, `hair` | Wind at the root and at the end, `length`, folds, `tongues` |

## The checks

`LIMITS` in `mannequin/checks.py`: each number with its reason, or where it comes from. Body and hands are measured against 634 balls that fill the real body (`run.sh body` finds them; the skin lies at most 1.3 cm outside of them, 2 mm in the mean). For every limit `tests/test_poses.py` holds one body just past it. `draw` measures the very body it draws.

The face has to be free and lit: rays from chin, jaw, mouth, cheeks and eyes to the lens and to the main light, against arms, hands, plate, collar and sword. `draw` sends them once more against everything that is drawn, hair too: a spot of 1.2 cm (12 mm to each side) around chin, mouth, cheeks and each eye has to be free. `check` does not know the hair.

**What a painter copies has to be seen** (T-263, R122). Three numbers ask it of every arm whose elbow and wrist lie in the picture: `forearm seen` (its length in the picture against the upper arm), `elbow seen` (the bend in the picture) and `forearm in sight` (not covered by the other arm).
Kaeda's Super Arts was sound in space and was painted wrongly twice: .73, 32 degrees and .44. It is kept as `tests/u01_super_refused.json` and has to stay refused. Nine variants in three rounds, each judged by somebody who did not pose: `docs/pictures/T-263/super-poses-round-1.jpg` to `-3.jpg`. Taken: E2.
A drawn bow points at the lens and would fail the first one: whoever poses an archer has to settle that first.

The AAOS ranges for neck, spine and hip were read in the excerpt of a search only; the pages did not open. Whoever needs them exactly looks them up again.

**What it does not see.** Look at these yourself, enlarged:

- whether a pose is beautiful, or says what it should; whether she could stand like this without falling
- thumbs behind a grip, and whether a hand looks as if it gripped hard: the judges of T-263 saw the upper hand as a little loose
- clothes: coat, hair or collar that run through each other, through the sword or an arm. Only sword and body are measured (sword against clothes: in the test with Blender, for Kaeda's three)
- the two hands and the two arms against each other, and shins against anything but the other leg
- the fingers of a hand that grips: they close around the shaft and lie behind it, so the lens may see none of a finger. Count the digits yourself. A hand laid on the hip is measured: bend, difference between neighbours, and how much of each of the five the lens sees
- a finger bent sideways or twisted about its own length; a hand that is held wrongly but within the limits
- the face: its expression, the eyelids; hair before an eye only when it reaches the 1.2 cm around its middle, and only in `draw`
- ankles and feet, and what lies below the edge of the picture, but for crossing legs
- light: whether an edge can still be read, or a surface is burnt out

## Another hero

`heroes/<id>.json`: shape files of the body, eyes, clothes, hair, weapon. New shape files: `run.sh pin`. Then `run.sh body <id>` writes the bones that the checks use.
Only a sword can be drawn. The hands for a bow and a shield work and are tested; the things themselves are not built.

## As black shapes at 120 pixels

![Black shapes](pictures/kaeda_shapes.png)

Arts, True Arts, Super Arts. A fresh judge who knew nothing of the game read this set (28 December) as "relaxed, cocky and sure of itself", "stern and composed" and "tense, either about to strike or posing in triumph". All three were told apart. Most alike, "by a small margin": Arts and Super Arts, because the sword lies at nearly the same slant; the hand on the hip and the wind part them. Super Arts was the most violent; the other two were "close", True Arts the calmer one.

Super Arts was posed anew after that (T-263). Three more judges, one for each round, read its sword in the shape at once; the arms are one lump in every shape.

Known and accepted: in the shape of True Arts the judge saw no weapon and no hands, because they lie before the body. Colour and light of the painted picture have to carry it: the blade brighter than coat and trousers, the hands apart from the chest.

## Licences

`docs/BORROWED.md`. Only `mannequin/blender_picture.py` imports Blender, and only that file is under the GPL; a test keeps it so. The body is CC0 data, and no code of the add-on runs.
The pictures are for painting over. They do not go into the app.
