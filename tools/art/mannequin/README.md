# The mannequin

We pose the body, so hands, knees and eyes are right before a model paints over it. `docs/ART_NORTH_STAR.md`, steps 1 to 3.

![Kaeda: Arts, True Arts, Super Arts](pictures/kaeda.png)

Arts: she rests the sword, sure of herself. True Arts: she leans into a rising cut, weight on the front leg. Super Arts: the burning blade drawn back over her head, shoulders against hips, hair and coat follow its line.

```bash
tools/art/mannequin/run.sh check tools/art/mannequin/poses/u01_*.json    # the numbers, a second, no Blender
tools/art/mannequin/run.sh draw tools/art/mannequin/poses/u01_true.json --out /tmp/true.png   # 2048 pixels, about 5 minutes on 4 busy cores
tools/art/mannequin/run.sh --test                                        # runs in the normal check
MANNEQUIN_BLENDER=1 tools/art/mannequin/run.sh --test test_same_twice    # the test that draws, by hand
```

`draw` writes the picture, `_shape.png` (black, 120 pixels) and `.json` (every check with its number). It refuses a pose that fails a check; `--anyway` draws it to see why.
Drawing needs Python 3.13. The first time it fetches Blender (430 MB) and the body data to `~/.cache/gacha-rpg-mannequin`, both with pinned checksums.

## A pose file

One unit is ten centimetres. x goes to her left (right in the picture), y up, z to us. L and R are hers. Angles are degrees.

| Field | Means |
|---|---|
| `step`, `action`, `feeling` | For the person and the prompt |
| `camera` | `look` the point in the middle, `wide` the width seen there, `lens` in mm, `below` degrees from below, `roll` tilt |
| `hips`, `chest`, `head` | `turn`, `lean`, `side`. The chest counts from the hips, the head from the chest |
| `gaze` | `"us"` or a point. Both eyes are turned to it |
| `weapon` | `at` from the chest, `points` the way of the blade, `flat` the way its flat side looks. It is one straight line; the fists go to it, never it to the fists. `"leaves": "bottom"` lets this one pose's blade run out at the lower edge, half of it must stay; `strikes` breaks the ground at the tip |
| `hands` | Each hand has a `job`: `shaft` (`along` the grip), `handle` and `string` (`at`, `way`, `radius`), `fist` (`at`, `fingers`, `palm`), `hip`. `elbow` swings the elbow out |
| `legs` | `front`, `out`, `turn`, `knee`. A knee below 0 would bend forward and is refused |
| `coat`, `hair` | Wind at the root and at the end, `length`, folds, `tongues` |

The checks and their limits: `LIMITS` in `mannequin/checks.py`. Those marked "ours" are not in the north star but set here. The sword must lie wholly in the picture, and the edge cuts near the middle of the thigh.

`poses/choice/`: three knights for True Arts, for the person to choose from. `a` shows the whole sword, `b` is cut at the thigh and shows only a third of the blade, so the check refuses it until somebody decides.

## Another hero

`heroes/<id>.json`: shape files of the body, eyes, clothes, hair, weapon. New shape files: `run.sh pin`. Then `run.sh body <id>` writes the bones that the checks use.
Only a sword can be drawn. The hands for a bow and a shield work and are tested; the things themselves are not built.

## As black shapes at 120 pixels

![Black shapes](pictures/kaeda_shapes.png)

Arts, True Arts, Super Arts. **Owed:** a fresh judge has not looked at them yet; the maker does not judge his own work.

## Licences

`docs/BORROWED.md`. Only `mannequin/blender_picture.py` imports Blender, and only that file is under the GPL; a test keeps it so. The body is CC0 data, and no code of the add-on runs.
The pictures are for painting over. They do not go into the app.
