# Art tools: cut out, check, pack

Turns the clips of one unit into atlases, `animation.json` and a contact sheet (steps 6 to 9 and 11 of 15.3 in the spec).

```
tools/art/post/run.sh run <unit folder> --out <folder>                  the whole unit
tools/art/post/run.sh run <unit folder> --out <folder> --action skill   one new clip, for a quick look
tools/art/post/run.sh run <unit folder> --out <folder> --partial        pack although actions are missing
tools/art/post/run.sh --test                                            the tests
```

| Exit | Means | What to do |
|---|---|---|
| 0 | Every check passed, atlases and `animation.json` are written | Reviewer looks at `contact_sheet.png` |
| 1 | A clip failed. Only `report.json` and `contact_sheet.png` are written, an older pack in the folder stays | Retake the clip. `report.json` says which check, how much, and why |
| 2 | The input is wrong: a missing file, a background that is not green | Fix the input. A retake does not help. No report is written |

Needs only `python3` with `venv`, and the internet on the first run. The packages are pinned with fingerprints in `requirements.txt` and go to
`~/.cache/gacha-rpg-art-post`, outside the project (`ART_POST_CACHE` moves it). ffmpeg need not be installed: OpenCV's package
brings its own reader (H.264, VP9 and others).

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
  "anchors": { "weapon": [250, 210] },
  "actions": {
    "idle": { "clip": "clips/idle.mp4" },
    "skill": {
      "clip": "clips/skill.mp4", "start": 0, "hit": 41, "end": 96,
      "effects": [{ "frame": 7, "id": "fx_fire_slash_m", "at": "weapon" }]
    }
  }
}
```

- `kind`: `unit`, `ascended` (adds `super_arts`) or `boss` (768 px at 12 frames per second).
- `clip`: a video, or a folder of numbered PNG files, inside the unit folder. Any size and frame rate, at least 2 frames and at least half as many as the action needs.
- `master` stands on the same flat green, whole body, nothing cropped. A PNG with a clear background works too.
- **The first frame of every clip shows the pose of the master.** The size of the figure is taken from it.
- **The green is flat and stays green in every frame.** Not exactly one value: it is measured in each frame. Noise, green light on the figure and slow drift are fine. Shadows on the ground, glow and effects are not.
- `start`, `hit`, `end`, `loop_start` (victory): frame numbers of the clip, from 0. The table's hit frame shows exactly `hit`. What is left out is guessed and listed under `guessed` in the report. **Look at a guessed hit on the contact sheet**: the guess is the widest reach, often a few frames late.
- `feet`, if the usual one of the action does not fit: `planted` (one foot stays), `stride` (walking on the spot), `leap` (on the ground only at the start and the end), `fall`.
- `figure`: height in pixels, if this unit is not the usual 260 (boss 520).
- A character that wears green is recognised from the master: then only the rim is cleaned of green.

## What comes out (T-028 reads this)

`animation.json` is the example of 15.6 plus what a player needs to find the pictures:

```json
{
  "unit": "u_fire_attacker_01",
  "fps": 24,
  "pivot": [192, 344],
  "frame_size": [384, 384],
  "atlases": [{ "file": "atlas_0.png", "size": [2040, 1980] }],
  "anchors": { "weapon": [250, 210] },
  "actions": {
    "skill": {
      "frames": 20,
      "loop": false,
      "hits": [9],
      "effects": [{ "frame": 7, "id": "fx_fire_slash_m", "at": "weapon" }],
      "sprites": [{ "atlas": 0, "rect": [3, 3, 141, 262], "offset": [110, 82] }]
    }
  }
}
```

- **All positions are pixels from the top left, y goes down.** Unity counts from the bottom left: `y_unity = height - y - h`.
- **Frames count from 0.** Hit frame 9 of `skill` is the tenth picture and starts 9/24 of a second after the action.
- `sprites` has one entry for each frame. `rect` is x, y, width, height in the atlas. `offset` is where its top left corner lies on the `frame_size` canvas. The empty border is cut away. Equal frames share a `rect`.
- `pivot` is the point on the ground between the feet, on the canvas.
- `loop_from` is there only when it is not 0: `victory` has 12, so frames 0 to 11 play once and 12 to 23 repeat.
- `anchors` is there only when `unit.json` has it: named points on the canvas for the `at` of effects. They do not follow the motion. `pivot` is always a known name.
- `hits` and `effects` are always there, if need be empty.
- Colours are not multiplied by alpha. Clear pixels next to the figure carry its colour, so blending pulls in no black or green.
- Atlases are at most 2040 x 2040, with 6 clear pixels between frames and sides that divide by 12 (whole ASTC 6x6 blocks). Frames are never turned.

`report.json` keeps, for each action, every check with value and limit, the clip frames used, and fingerprints of the clips and settings.

## The checks

| Check | Fails when | 15.4 |
|---|---|---|
| `feet` | The feet are 2 px or more from their place, in the finished frames | feet position |
| `height` | More than 2% off the master. `idle`: every frame. `move`: the middle value. Attacks: first and last frame. Others: first frame, because they crouch, fall or lift a weapon | same height |
| `shape` | The first frame covers 20% more or less than the master | same height |
| `palette`, `palette_use` | Colours the master does not have, or the right colours in other places | palette distance |
| `limbs` | More parts stick out than in the master. Strict for `idle` only, other actions may show two more | no extra limbs |
| `objects` | Something in the picture does not touch the figure | no extra objects |
| `camera_pan`, `camera_zoom` | The whole figure wanders or grows | no camera move |
| `loop` | The step from last to first frame is bigger than the usual step of the loop | loops match |
| `edges_green`, `edges_soft`, `screen` | Green on the rim, a haze around it (measured as on a figure of 260 px), or an uneven green | clean edges |
| `cropped` | A part touches the border of the clip or of the canvas | step 3 of 15.3 |

What a script cannot see stays with the reviewer: an extra limb in a fast attack, a melting face, weight. The limits are in `settings.json`.
They were set with drawn clips. Tune them with the first real ones, and write down why.

## How it works

1. `clip.py` picks the source frames. Nothing is blended.
2. `cutout.py` measures the green in each frame and takes it off by how much greener a pixel is than its red and blue. The rim gets its colour from just inside.
3. `align.py` finds the soles to a part of a pixel and undoes the slow drift and slips up to 4 px. Bigger jumps stay in, so that `feet` catches them.
4. `finish.py` lets a pixel keep its value until it really changes, evens the outline, and maps everything to the master's 64 colours with noise that is fixed to the canvas.
5. `checks.py`, `pack.py` (rectpack), `sheet.py`.

Not built: splitting a boss into 2 or 3 parts. A boss is packed as one figure today.
