# Motion tools

They play a score sheet into pictures, hold it against our limits and help with new drawings. The way and the fields of a sheet: `docs/MOTION.md`.
Not part of the app, a drawing board: whatever looks right here is then built in Unity.

```bash
export MOTION_HOME=/tmp/<project>-<ticket>-worker/motion    # sources.json, the ready parts and all that is made. Never in the repo
tools/motion/run.sh prep.py                                 # our drawings -> parts, once, about a minute
python3 -I tools/motion/score_u01.py                        # writes scores/u01/*.json
tools/motion/run.sh play.py sheet out.png skill 0 2.75 .07  # look at it
tools/motion/run.sh check.py out.json skill                 # limits, and check_skill.png in the home folder
scripts/turn.sh --long tools/motion/film.sh kaeda           # the whole film, 10 to 15 minutes on 4 cores, needs ffmpeg
tools/motion/run.sh check.py --giant client/Assets/Game/Effects/Tests/Logic/film7_giant.json   # the outline of the giant as a grid of numbers, for the tests of the app
tools/motion/run.sh flash.py film.mp4                       # how often places change between light and dark
tools/motion/run.sh --test                                  # one minute, with figures made by numbers, step 36 of the check
```

| Tool | Does |
|---|---|
| `play.py`, `scores/`, `score_u01.py`, `sound.py`, `film.sh` | The player, the sheets, who writes them, sounds made by numbers, the film |
| `check.py`, `flash.py`, `rules.json` | All limits of R87 and R91, each explained in `rules.json`; `check.py` ends with 1 when one is broken and says where |
| `links.py`, `weapon_u01.json` | How large the hero is, where hero and enemy stand, and what each line of a sheet hangs on (enemy, hero, weapon, which hit). Shared with the packer |
| `app/<unit>/motion.json` | The same sheets for the app, written by `tools/art/post/run.sh motion u01 --out tools/motion/app/u01`. After every change of a sheet: a test asks for it |
| `states.py`, `towers.py` | The weapon whole, breaking and freed, and the smears of a swing, called by `prep.py`. The burning cities on the horizon |
| `water.py`, `shapes_water.json` | Water with body, rim and foam, drawn by numbers, for `element: water` in `sources.json` (recipe in `docs/MOTION.md`). The second file: one picture for each shape, with its words, the moves it is for (`where`), its place (`takes`) and the faults to look for (`watch`) |
| `staff.py`, `weapon_u02.json` | What `sword.py` is for a sword, for a staff with a hanging lantern: cut from the still, turned in whole pixels, the lantern hangs down by itself. Writes the place of the lantern back as `tip`. With `old`, the outlines of the staff the seller drew, it takes that one out first |
| `showcase.json` | The measured beats of the three showcases |
| `drawings.py`, `drawings_<unit>.json` | The job for a sheet of drawings. Buys nothing. One drawing alone for a hero who is wider than a quarter of a sheet (`drawings_u04.json`). `holds`: another sentence about the weapon, for fists and a shield. `serves`, `shorter` (legs that came out too long lose whole rows), `later` (not bought): for `art-src/units/take.py` (T-260) |
| `plan_u02.py` | The rough plan of the poses that goes along with a sheet as picture 2 (`plans` in `drawings_u02.json`), taken into `art-src` with `tools/art/jobs/run.sh still` |
| `face.py` | A second measure for the size of a head: the face of the still laid over a drawing in many sizes and turns. From likeness .9 on its size can be trusted. It is honest for size only: the limit stays the hair (`lineup.py`), and who it is the eye decides |
| `mend_u02.py` | Faults of Maren's bought drawings, mended in the pixels, each with its box; the head of `command` for the four drawings of her first sheet (so `command` has to lie in the folder), the scarf tabs of her still |
| `split.py`, `lineup.py`, `sword.py` | Sheet into drawings, drawings against the still (`--hair violet` for u02), the right weapon into each |
| `measure.py` | A new recording into numbers and a first sheet. Recordings are only looked at: never in the repo, never traced, never in a prompt (law 7) |

`MOTION_UNIT` (u01) picks the folder in `scores/`, `MOTION_SCORES` any other folder.

## sources.json

Maren's lies here, `sources_u02.json`: `run.sh prep.py tools/motion/sources_u02.json`, nothing else is needed. `from_project`: places count from the root of the project. `staff`: `staff.py` lays the right staff into every drawing.

```json
{ "field": { "far": "...png", "middle": "...png", "ground": "...png" },
  "enemy": "...png", "enemy_hurt": "...png", "enemy_fight": "...png",
  "poses": { "strike": ["<pack folder>", "skill", 7], "run": "run.png" },
  "weapon": { "from": "strike", "guard": [93.5, 147], "tip": [69, 65], "drawings": { "hit": { "guard": [107.5, 200], "tip": [27, 228], "smears": { "sm_down": 75 } } } },
  "showcase": ".../showcase_*/showcase_*.png", "effects": "...", "aura": "...png" }
```

- `middle`, `ground` and the enemies stand on flat green. `enemy_hurt` has two on one picture: struck at the left, on his knee at the right. `enemy_fight` has four: wind-up, strike, the first moment of a blow, sinking down.
- `poses`: a picture of 256 x 256, or a place in a pack of `tools/art/post`. All 27 names stand in `tests/test_motion.py`.
- `weapon`: `weapon_u01.json` holds these points for Kaeda. The drawing with the best weapon, and guard and tip in every drawing that needs the three states. `smears`: a new drawing and by how many degrees the weapon came to this place.
- `painted` (water only): `{ "pillar": "...png" }` takes one bought picture for a shape and makes the whole series out of it; `{}` is water by numbers. Places: `pillar`, `burst`, `slash_a`, `slash_b` (the great wave, also the sea at the horizon), `crack` (the pool). Maren uses all five, the pictures are named in `shapes_water.json` (`chosen`). Without them write her sheets with `MOTION_WAITING=burst,wave`.
- `showcase`: `*` becomes `arts_cut`, `true_layer_back` and so on. `effects`: a folder with `slash_a/level-0-1/generated.png`, `slash_a_2`, `slash_a_3` and the others.
- Field, enemy and aura are on main (`git lfs pull --include "art-src/units/menu/still/**"`). Kaeda's new drawings, the effects and the showcases come with T-031.

## weapon.json, for sword.py

`from`: the drawing with the right weapon, `guard` and `tip` in it, and `drawings`: for each `in`, `out`, `guard`, `tip` as drawn, and if needed `to` (where the tip shall be), `floor` (nothing below this row), `behind` (the weapon is behind the body), `above` (held overhead).
