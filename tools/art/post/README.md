# Art tools: cut out, read back pixels, retime, check, pack, compare

Turns the key poses or the clips of one unit into atlases, `animation.json` and pictures for the reviewer (steps 6 to 9 and 11 of 15.3 in the spec, 9.2 and 9.3 of the design add-on).

**Frames count from 1 everywhere** (ruling R26): in clips, in `unit.json`, in `animation.json` and in the report. A clip of 96 frames has the frames 1 to 96.

```
tools/art/post/run.sh run <unit folder> --out <folder>                  the whole unit
tools/art/post/run.sh run <unit folder> --out <folder> --action skill   look at one new clip, packs nothing
tools/art/post/run.sh run <unit folder> --out <folder> --partial        pack although actions are missing
tools/art/post/run.sh grid <large picture> --out <new folder>/still.png     read a large picture back into its pixels
tools/art/post/run.sh compare --way "A=<pack>" --way "B=<pack>" --action skill --out <folder>     several ways beside each other
tools/art/post/run.sh motion u01 --out <folder> [--parts <home of tools/motion>]                  the score sheets for the app, and their pictures
tools/art/post/run.sh --cutouts [--write | --looked <name>]             nothing looks cut out and glued on (below)
tools/art/post/run.sh --test                                            the tests: every test_*.py in tests/, found by itself (every.py)
tools/art/post/run.sh --test-pictures                                   those in tests/pictures/, which look at real pictures: git lfs pull first
```

| Exit | Means | What to do |
|---|---|---|
| 0 | Every check passed. Atlases and `animation.json` are written, except with `--action` | The reviewer looks at `contact_sheet.png`, `quarter_speed.webp` and `held_poses.png` |
| 1 | A clip failed. Only `report.json` and the pictures for the reviewer are written, an older pack in the folder stays | `report.json` says which check, how much, and why. Mostly: retake the clip. `faces_left`: look at the still, then set `mirror`. `windup`, `strike`, `strike_fastest`: look at `back` and `hit` first, above all when they were guessed |
| 2 | The input is wrong: a missing file, a typing mistake in `unit.json`, a still that wears the colour of its screen | Fix the input. A retake does not help. No report is written |
| 3 | A fault in these tools | Report it |

A pack is made in a folder beside `--out` and moved in at the end, `animation.json` last. When something breaks on the way, the old pack stays.
Other files in the folder, such as Unity's `.meta`, are left alone. `--action` replaces only the report and the pictures for the reviewer.

Needs only `python3` with `venv`, and the internet on the first run. The packages are pinned with fingerprints in `requirements.txt` and go to
`~/.cache/gacha-rpg-art-post`, outside the project (`ART_POST_CACHE` moves it). ffmpeg need not be installed: OpenCV's package
brings its own reader (H.264, VP9 and others).

## Key poses in true pixels (ruling R66)

A battle figure is 96 to 110 pixels high on 256 x 256, made of a few poses that are held. The whole way for free: `python3 tools/art/demo.py <new folder>`.

1. **The still**: `run.sh grid big.png --out .../still.png`. It finds the grid of the drawn "pixels", takes one color for each, takes off the flat background without a rim of its
   color, and stands the soles on the ground line (y 232, x 128). At most 48 colors. A picture without a clear grid is refused with the reason (exit 2): make it again, do not shrink it.
   A first still is also held against the family of `art-src/style.md`: its rows against `rows` in the `figure.json` of its unit folder (R77), else 96 to 110;
   where a staff, a ring or a hat rises above the head, `crown` there marks the top of the hair, `[x, y]` in the still, by eye (then it is not measured: mark it anew after a new still); `frame` and `feet` belong together, 256 with 128,232 or 320 with 160,296;
   its canvas from `frame` and `feet` there (256 with 128,232, or 320 with 160,296 for the tank; a pose takes the canvas of its still);
   a dark outline on 68% of the rim (u01 has 74%), at least 24 colors.
   It says "look here" when the grid is weak, when a pose has other numbers of cells than the canvas (256), and when something near the color of the screen was cleared.
   `asset.json` goes along, with what was changed and without the old approval. A person looks at it and approves it.
2. **Each pose**: the same with `--still still.png --weapon 101,203,68,218` (grip and tip in the still). It gets exactly the still's colors. For a leap: `--lift 20`. One picture of a strip: `--part 3`.
   Then it is held against the still: height, length of the weapon, colors, stray pixels, a second weapon, more limbs, feet off the ground.
   Each finding says "look here". **It never says that a pose is good. No script can.**
3. **unit.json** names the poses:

```json
{
  "unit": "u01", "kind": "unit", "pixels": true, "master": "still.png",
  "weapon": [[101, 203], [68, 218]],
  "anchors": { "weapon": [90, 180] },
  "actions": {
    "idle": { "poses": [{ "picture": "idle_1.png" }, { "picture": "idle_2.png" }] },
    "skill": { "hit": 3, "poses": [{ "picture": "a.png" }, { "picture": "b.png" }, { "picture": "hit.png" }, { "picture": "after.png" }],
               "effects": [{ "frame": 9, "id": "fx_fire_slash_m", "at": "weapon" }] }
  }
}
```

   - `hit`: which pose strikes, from 1. It begins on the hit frame of the table below and stands through "held". The poses before it share the wind-up, the last of them stands longest,
     also through the smear frame. The poses after it share the way back.
   - `hold` on every pose of an action sets the frames by hand. They must add up, and the strike must begin on the hit frame.
   - `weapon` on a pose: its two ends by hand, where the script does not find the weapon.
   - Light, slash and smear are effects of the app, never painted into the body. So there is no `smear` here.
   - Clips are not taken: a clip can be the guide of a pose, see `../jobs/README.md`. Units made of clips work as before.
4. `run.sh run` packs it into the same format as clips. A held pose lies in the atlas once and is named in many frames.
5. `run.sh compare` reads finished packs and writes `compare_<action>.webp` (1080 wide, one row for each way, quiet and busy ground, real holds) and `compare_<action>.png` (every pose).

## The score sheets of the abilities (T-158)

`run.sh motion u01 --out <folder>` turns the sheets the film plays (`tools/motion/scores/u01`) into `motion.json`; with `--parts` it also packs every picture
they name: drawings of the hero, large effects, showcases, and the enemy into `enemy/`. Files, fields and budget: `docs/MOTION.md`, "The data of an ability".
There is no frame number in `motion.json`: it counts in seconds. Only the hits have numbers, and those are the ones of the sim, whose first hit is called 0.
With `--drawings` beside it only the hero himself is packed: that is what `client/Assets/Art/Units/u01` holds until the effects come (T-160).
Something unknown, missing, empty or too large is refused (exit 2) and an older pack stays as it was.

## What goes in (T-026 writes this)

```
<unit folder>/
  unit.json
  master.png          the approved battle still
  clips/skill.mp4     one clip for each action
```

```json
{
  "unit": "u01",
  "kind": "unit",
  "master": "master.png",
  "screen": "green",
  "color": "#ff7a30",
  "anchors": { "weapon": [134, 210] },
  "actions": {
    "idle": { "clip": "clips/idle.mp4" },
    "skill": {
      "clip": "clips/skill.mp4", "start": 1, "back": 28, "hit": 42, "end": 96,
      "effects": [{ "frame": 7, "id": "fx_fire_slash_m", "at": "weapon" }]
    }
  }
}
```

- `kind`: `unit`, `ascended` (adds `super_arts`) or `boss` (768 px at 12 frames per second).
- `clip`: a video, or a folder of numbered PNG files, inside the unit folder. Any size and frame rate, at least 2 frames and at least half as many as the action needs.
- `screen`: `green` (when left out), `blue` or `magenta`. **A character must not wear the colour of its screen**: no method can tell a green coat in front of green from a hole. Such a still is refused (exit 2), unless the colour is the screen's own to within about 10 of 255: then it is a hole, which only the contact sheet shows. Teal, mint and lime (green up to 18 above the higher of red and blue) are fine on green. Green clothes go on magenta or blue.
- **Battle figures face left, towards the enemy.** A strike that goes to the right is refused (`faces_left`), because mostly the figure faces right then. **Look at the still first**:
  - It faces right: `"mirror": true` turns the still and all clips as they are read, a retake is not needed. Anchors and smears belong to the finished, turned picture.
  - It does face left, as a caster who leans back at the hit: write `"mirror": false`. That says a person has looked, and the refusal becomes a note.
  - With no attack clip in the run no script can tell the side: then the sheet asks you.
- `color`: the unit's colour, for its smear. Must be there when there is an attack.
- `see_through`: `true` when the still really has glass or a thin veil. It stays half clear, a little more solid than it was. Without this it is refused, because half clear and "near the screen's colour" look the same.
- `master` stands on the same flat screen, whole body, nothing cropped. A PNG with a clear background works too.
- **The first frame of every clip shows the pose of the master.** The size of the figure is taken from it.
- **The screen is flat in every frame.** Not exactly one value: it is measured in each frame. Noise, a gentle slope of light, screen light on the figure and slow drift are fine. Shadows on the ground, glow and effects are not.
- `start`, `back` and `hit` (attacks), `end`, `loop_start` (victory): frame numbers of the clip, from 1. `back` is the furthest wind-up, `hit` the strike pose. Both are shown exactly and held, so choose the strongest pictures. At least one frame lies between them. What is left out is guessed and listed under `guessed` in the report. **Look at a guess on the contact sheet**: the hit is where the reach is first at its widest, the wind-up is the pose that differs most from the first frame and the hit. Both can be a few frames off.
- `smear` (attacks): the arc for the smear frame, see below.
- `feet`, if the usual one of the action does not fit: `both` (both feet stay: idle, guard, hit), `planted` (one foot stays, the other may step: attacks, victory), `stride` (walking on the spot), `leap` (on the ground only at the start and the end), `fall`.
- `figure`: height in pixels, if this unit is not the usual 260 (boss 520).
- A key that is not known, or a value of the wrong kind, is refused.

## Timing of attacks

A video model moves at one even speed, which looks like floating. Every attack is retimed to 9.2 of the design add-on:

| At 24 fps | Wind-up | Held | Smear | Hit | Held | Recover |
|---|---|---|---|---|---|---|
| basic, 12 | 1 to 3 | | 4 | **5** | 6 to 7 | 8 to 12 |
| skill, 20 | 1 to 6 | 7 | 8 | **9** | 10 to 12 | 13 to 20 |
| arts, 30 | 1 to 9 | 10 to 12 | 13 | **14** | 15 to 19 | 20 to 30 |
| true and super arts, 36 | 1 to 12 | 13 to 16 | 17 | **18** | 19 to 24 | 25 to 36 |

| Boss, at 12 fps | Wind-up | Held | Smear | Hit | Held | Recover |
|---|---|---|---|---|---|---|
| basic, 6 | 1 | | 2 | **3** | 4 | 5 to 6 |
| skill, 10 | 1 to 2 | 3 | 4 | **5** | 6 to 7 | 8 to 10 |
| arts, 15 | 1 to 4 | 5 to 6 | 7 | **8** | 9 to 11 | 12 to 15 |
| true arts, 18 | 1 to 6 | 7 to 8 | 9 | **10** | 11 to 13 | 14 to 18 |

- The rows for 36 frames and for bosses are ours: the same shape, scaled so that a hit lands at the same moment. They come from `timing` in `settings.json`.
- **Held means the very same picture**: frame 7 of `skill` is frame 6 again, 10 to 12 are frame 9 again. They share one place in the atlas.
- With one or two wind-up frames (a boss's basic and skill) there is no time for the first pose: they show the wound pose at once, or half way and then the wound pose. The first frame of the clip is still checked against the still.
- The smear frame is the picture half way through the strike. The tool marks it, it does not draw the arc: `smear` in `animation.json`, a frame in the unit's colour on the sheet, and `smear_<action>.png` with that frame on the whole canvas to draw over.
  Draw the stretched arc of the weapon on a clear canvas of the same size (384, boss 768), put the PNG in the unit folder, name it as `smear` of that action, and run again: it is laid over that one frame. More than half of it must be near `color`. A bright core is fine.

## What comes out (T-028 reads this)

`animation.json` is the example of 15.6 plus what a player needs to find the pictures:

```json
{
  "unit": "u_fire_attacker_01",
  "fps": 24,
  "pivot": [192, 344],
  "frame_size": [384, 384],
  "atlases": [{ "file": "atlas_0.png", "size": [2040, 1980] }],
  "color": "#ff7a30",
  "anchors": { "weapon": [134, 210] },
  "actions": {
    "skill": {
      "frames": 20,
      "loop": false,
      "smear": 8,
      "hits": [9],
      "effects": [{ "frame": 7, "id": "fx_fire_slash_m", "at": "weapon" }],
      "sprites": [{ "atlas": 0, "rect": [3, 3, 141, 262], "offset": [110, 82] }]
    }
  }
}
```

- **All positions are pixels from the top left, y goes down.** Unity counts from the bottom left: `y_unity = height - y - h`.
- **Frames count from 1.** Hit frame 9 of `skill` is the ninth picture, `sprites[8]` in a language that counts from zero, and starts 8/24 of a second after the action.
- `sprites` has one entry for each frame. `rect` is x, y, width, height in the atlas. `offset` is where its top left corner lies on the `frame_size` canvas. The empty border is cut away. Equal frames share a `rect`.
- `pivot` is the point on the ground between the feet, on the canvas.
- `loop_from` is there only when it is not 1: `victory` has 13, so frames 1 to 12 play once and 13 to 24 repeat.
- `smear` is there for attacks: the frame before the hit. `color` is the unit's colour from `unit.json`.
- `anchors` is there only when `unit.json` has it: named points on the canvas for the `at` of effects. They do not follow the motion. `pivot` is always a known name.
- `hits` and `effects` are always there, if need be empty.
- Colours are not multiplied by alpha. Clear pixels next to the figure carry its colour, so blending pulls in no black or green.
- Atlases are at most 2040 x 2040, with 6 clear pixels between frames and sides that divide by 12 (whole ASTC 6x6 blocks). Frames are never turned.

For the reviewer, also when a clip failed:

- `contact_sheet.png`: every frame with its number and what it is, and above each action in words what to look at.
- `quarter_speed.webp`: all actions at a quarter of their speed, opens in every browser. Loops go round twice, the line is the ground.
- `held_poses.png`: the poses that stand still, at full size, beside the approved still, each also as an outline.

`report.json` keeps, for each action, `notes` (in words, also on the sheet as "Look here": a hop that was taken out as drift, thin hair that lost strength or colour, brown or red that may have shifted; a note does not fail a clip), `worst_place` (shown on the sheet at 200% beside the still), every check with value and limit, the clip frames used, and fingerprints of the clips and settings.

## The checks

| Check | Fails when | 15.4 |
|---|---|---|
| `feet` | A foot is 2 px or more from its place in the master, or cannot be found, in the finished frames. A foot may be hidden in up to a third of the frames, but only behind something that covers it, and with the body on the ground. Both feet in `idle`, `guard` and `hit` | feet position |
| `height` | More than 2% off the master. `idle`: every frame. `move`: the middle value. Attacks: first and last frame. Others: first frame, because they crouch, fall or lift a weapon | same height |
| `shape` | The first frame covers 20% more or less than the master | same height |
| `palette`, `palette_use` | Colours the master does not have, or the right colours in other places, for 2 frames or more | palette distance |
| `limbs` | More parts stick out than in the master. Strict for `idle` only, other actions may show two more | no extra limbs |
| `objects` | Something in the picture does not touch the figure | no extra objects |
| `camera_pan`, `camera_zoom` | The whole figure wanders, or the torso grows or shrinks by 3%, also for a moment | no camera move |
| `loop` | The step from last to first frame is bigger than the usual step of the loop | loops match |
| `edges_screen`, `inside_screen`, `edges_soft`, `screen` | The screen's colour on the rim or inside the figure, a haze around it (measured as on a figure of 260 px), or an uneven screen | clean edges |
| `turned` | The first frame fits the mirrored still better than the still | |
| `faces_left` | From wind-up to hit, the figure with its weapon goes to the right by more than 1% of its height | C6 |
| `held` | A frame that must stand still is not the very same picture | 9.2 |
| `windup` | Next to nothing moves from the first pose to `back` | 9.2 |
| `strike` | Next to nothing moves in the strike | 9.2 |
| `strike_fastest` | Even speed: a step outside the strike moves as much as the smaller of the two strike steps, or more. From 70% there is a note. Counted is all that changed place, in outline and in colour, times how far it went | 9.2 |
| `cropped` | A part touches the border of the clip or of the canvas | step 3 of 15.3 |

What a script cannot see stays with the reviewer: whether the wind-up leans away and the held poses are strong (a missing lean is noted), an extra limb in a fast attack, a melting face, weight. The limits are in `settings.json`.
They were set with drawn clips only, `strike_right` (1%), `strike_least` and `turned_times` too: no real strike has been measured yet. Tune them with the first real ones, and write down why.

## How it works

1. `clip.py` picks the source frames and retimes attacks. Nothing is blended. Wind-up and way back slow down a little towards their end (slow in and slow out).
2. `cutout.py` takes the screen off with the published colour-difference matte (Vlahos, in Smith and Blinn, "Blue Screen Matting", SIGGRAPH 1996), subtracts the screen's share from mixed pixels, and limits spill to the average of the other two channels, like ffmpeg's `despill`. Single hairs are solved against the character's own colours. The sure inside (a trimap: more than 3 px from the rim and hardly tinted) is solid and keeps its colour. The still is compared before and after cutting: if over 2% of its inside changed, it is refused (exit 2).
3. `align.py` follows each foot of the master from frame to frame (OpenCV template matching) and undoes the slow drift, in the clip's own time, and slips up to 4 px (8 on a boss). Bigger jumps stay in, so that `feet` catches them. A foot that is not near its last place is looked for in the whole picture. A whole body that moves at once without changing its shape counts as `camera_pan`. A blade below the soles does not disturb it.
4. `finish.py` lets a pixel keep its value until it really changes (a pose that stands still starts afresh), evens the outline of thick parts, and maps everything to the master's 64 colours with noise that is fixed to the canvas.
5. `checks.py`, `sheet.py`, `review.py`, and `pack.py`: frames in rows, the highest first, each row as high as its first frame.

A boss in 2 or 3 parts is 2 or 3 unit folders, each packed by itself, and one `parts.json` (ruling R21).

## Nothing looks cut out and glued on (ruling R120, T-265)

`cutouts.py` measures every picture the app can load, but for the folders named in `cutouts.json` with a reason: a light cut off straight, a light in steps, a line of light round a body, glowing seams in a fight
ground, and in pictures of heroes a pale ring and every spot in the color of the old ground, also mixed with another color. Each spot is looked at once and kept with its place and size: a new one beside it is red again. The book keeps them in groups, each with its reason (`reasons`).
A whole figure also has a limit of its own for a thin pale line on its outline (`most`), and Kaeda's burning sword may not lose light or warmth over the violet of the pages (`fire`).
The five houses of the town are also held against what `town.py` made (`town_made` in `Art/Banners/asset.json`). After you changed or added a picture:

1. Look at it enlarged four times, on plain green for what is left over, and on the dark violet of the pages for what it looks like: half clear yellow is fine on green and olive there.
2. `git lfs pull`, then `run.sh --cutouts --write`. It refuses to write down a fault.
3. It names spots of a hero that nobody has looked at? If each is an eye, metal or cloth: `run.sh --cutouts --looked figure_u01`. If not, repair the picture.

`CutOutTests` in `client/Dotnet/Tests` is red as long as a picture is not in the book as it is now. It needs no Git LFS.
