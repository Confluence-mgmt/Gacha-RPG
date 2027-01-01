# How our heroes move

From an approved still to a hero who does all his abilities, and from there into the app. Worked out on Kaeda (films 5 to 7, 27 December 2026).
The numbers we follow: `docs/ABILITIES.md`. The tools: `tools/motion/README.md`. What the person wants: rulings R86, R87, R88.

## The way for the next hero

About 1.75 to 2.25 dollars a hero, most of it the three showcases.

**There first:** the approved still in true pixels (256 x 256, feet on row 232), the large picture it was read from (2048 x 2048), the approved key art, and the name of the one who leads him (last table of `docs/ABILITIES.md`).

1. **Read the five abilities of the leader.** Note for each when a hold begins, how long it lasts and when the light comes. Keep these times. Every blow has the same order: a held wind-up (.15 to .5 s), one picture of smear (.03), the blow, a stop (.05 to .18), a held drawing after it (.3 to .8).
2. **List the drawings.** Four for standing; weapon lifted, wound up, wound far back, in the swing, hit low, pressed low, swung through, back turned, pulled out; run (both legs, or he slides); leap; curled in the air; fall; hurt; on the knee, lying, win; **an end pose for each of the three finishes** (Kaeda: lunge, kneeling with the sword in the ground, standing free). Leave out what he does not do. A mage has: staff up, at the hip, thrust forward, floating, instead of wound back, pressed and pulled out.
3. **Buy them** ("Buying" below). `drawings.py` writes the job, `tools/art/jobs` sends it and keeps the record.
4. **Read them into pixels.** `split.py` cuts the sheet, then `tools/art/post/run.sh grid <picture> --still <still> --out <file>`. It must report cells of 8.0. Another number is another size: throw the drawing away.
5. **Measure** with `lineup.py`: the hair as wide as in the still within 3 pixels, the feet on rows 231 to 235, at most 48 colors. Then look: the same face, hands, side of the light.
6. **Lay the right weapon in** with `sword.py`: cut from one approved drawing, turned in whole pixels, laid over the one that was drawn too short. You give the points of guard and tip for each drawing. Free. In the lying and the kneeling drawing the weapon must touch the ground.
   The same points give, also free, the weapon in **three states** (whole, breaking, freed) and the **smears** of a swing (`states.py`).
7. **Showcases**: `art-src/u01/showcase/showcase.md` (comes with T-031). Three paintings, told apart by light and by the direction of the weapon, then cut into layers.
8. **Effects.** Three drawings for each shape, .03 a drawing; what comes between them, the tearing and the cooling is code (`prep.py`). The fire set exists: slash, second slash, burst, column, comet, crack, swirl, stones.
9. **Write the score sheets.** `score_u01.py` is the example. Look at each with `play.py sheet` at .07 s a picture.
10. **Check** with `check.py`, then the film, then a blind judge. Two tries for a drawing, then change the words or the way.

### Buying

Four drawings on one 2K picture cost .07 to .09, a single one .075 to .099. Ten of Kaeda and two of the giant: 8 pictures, .59 dollars, two of them thrown away.

| What worked | What failed |
|---|---|
| Picture 1 is the large picture of the still. From the second sheet on picture 2 is the first good sheet: "the right size" | Without picture 2 the figures of the second sheet were too small |
| "Do not make the figure smaller to make room for the weapon; let the weapon be shorter", then the weapon by code | Asking for the full weapon: a small figure or a weapon of another form |
| Say for each quarter where the weapon points, where hips and feet are | "A dynamic pose" |
| Tall drawings (leap, win with the weapon up) two on a picture | Four tall ones: cut off or small |
| No light, no smear, no effects in the drawing | Light painted into the body cannot be moved or dimmed |
| One single drawing (the fall) came 12% too small, the second try 30% too large. The first one is taken as it is, for .1 s inside the comet: enlarged it would have other pixels than the rest (R75) | A third try. Another seller at .03 got the shell of the sword wrong |

**A plan of the poses goes along** as picture 2 from the first sheet on (`plan_u02.py`, learned from the hound in `art-src/worlds/README.md`): flat blocks, each drawing at its true size and place. The seller follows it nearly to the pixel, so the poses of Maren's first sheet sat at the first try (.072 dollars). He copies its faults as faithfully: a strand of hair drawn as a spike comes back as a horn, a foot drawn to a point as a stake. Draw soft forms, and look at the plan as long as at the result.

**Joining two tries** (R116). When both tries for a drawing are used and refused, each for a fault in **another** part, the good parts may be joined by code. Not before the second try, not when one part is bad in both, and never to save a purchase. A script in `art-src/` takes whole parts from the two pictures on the grid of the pixels and draws nothing but the outline where they meet. The result is recorded with `run.sh still ... --script <the script> --reference <try 1> --reference <try 2>`, laid beside both tries and approved by somebody who did not make it, with the fault of each try that is gone named in the approval, and may then go along to a sheet. The two tries themselves stay refused. What the tool holds of this: `tools/art/jobs/README.md`, "Sheets".

**One head for all sheets.** Maren's first sheet, bought before there was a good one to go along, had another head than her still: a plain hood, and in `float` another woman. No words and no second try were needed: `mend_u02.py` lays the head of a good sheet over it, the same pixels moved by whole ones, free. It works when the head looks the same way in both. Look at the head of every drawing beside the still before anything else. `face.py` does not do that for you: it is honest for the **size** only. Four drawings with the very same head got .77, .86, .91 and .91 from it, because a sleeve or a staff behind the face counts too. The hair stays the limit, and who she is the eye decides.

| For one hero | Pictures | Dollars |
|---|---|---|
| 16 to 18 drawings of the body, one sheet drawn again | 5 to 6 | .40 to .55 |
| Three showcases, one drawn again, at the seller who draws light best | 4 | 1.25 to 1.40 |
| Shapes of his own element, shared by all of that element | 3 to 4 | .10 to .30 |

### An element made by code

Water began by code alone (`tools/motion/water.py`, all shapes in seconds, free), and that was not enough: two blind judges found the painted one clearly better. Today its five large shapes come from painted pictures: seven bought at .03, .21 dollars in all, two of them refused (`shapes_water.json`). By code are still the thirteen drawings made of each, and the ribbons, the swell, rings and sparks. The recipe for the next element:

1. **Three parts, not one color.** Water has a dark body, a pale rim and white foam. Name these three for the element first (stone: face, edge, dust). A fire in another color is not an element.
2. **A shape is a mask** (crescent, splash, column, lance, drop), cut out of simple curves. `paint` lays few flat steps of one color ramp into it along a flow, then the rim, the foam and the drops. No soft gradients: they look like light, not like a drawing.
3. **It goes in its own way.** Fire cools and gets dark. Water opens in round holes, draws itself together and leaves drops: soften the pattern before the holes are cut (`torn`, `soft`), or it breaks like glass.
4. **Same names as the fire** (slash_a, slash_b, burst, pillar, comet, crack, aura, stones, towers), so sheets, film and packer stay as they are. `links.py` holds the ramp, the tones and which unit has which element; `rules.json` the lightest color, no brighter to the eye than that of the fire.
5. **The ground and the horizon belong to it**: rings and the sea instead of cracks and burning cities.
6. **Let the blows grow** and end on one large clear shape. The same burst eight times is no climax.
7. **Then the shape that carries most is painted.** For water it is the column: stood up it is the pillar, laid down it is the jet. One picture for .03 dollars is enough, `water.column` makes the thirteen drawings of it (`painted` in `sources.json`). Ask for streams that run along the shape, not for curls: curled breakers one above the other look like a tree. Two judges who did not know what they saw both found the painted one clearly better. Measure the light again afterwards: painted foam is brighter than foam by numbers.

## The score sheet

One JSON file for an ability, `tools/motion/scores/<unit>/`. Seconds count from the end of the showcase. x: 0 left, 1 right, y: height over the ground, both in widths of the field.
**Film and app show the hero equally big:** one pixel of the art is 2 pixels of a screen 1080 wide (R75, `PIXEL` in `links.py`), so a hero of 104 rows is 208 high, a sixth of the width of the field. When a drawing is stretched for a moment, whole rows are doubled. Only the camera enlarges.

| Field | Says |
|---|---|
| `length`, `start`, `ability`, `name`, `showcase {kind, name}` | `start`: where the run to the enemy ends (0 if left out). When the hero is struck or falls: where he flinches, for the wind-up of the enemy before it belongs to the film alone; the packer warns when he stands still first. `kind`: arts, true or super. A Skill and the plain attack have none (R88) |
| `weapon` | `at, state`: 0 whole, 1 breaking, 2 freed |
| `body` | `at, pose, x, y, go` (how long the move takes), `look` (plain, tense, white, fire), `flash`, `right`, `shade`. `none`: not to be seen |
| `effects` | `at, what, x, y, w, for, rot, flip`, `layer` (back, floor, under, mid, over), `tone` (storm, deep), `slim`, `hot` (how long at full light), `alpha`, `thin`. `what`: slash_a, slash_b, burst, pillar, comet, crack, aura, gather, glint, ring, rays, embers, rocks, dust, cone, crater, towers |
| `hits` | `at, push, numbers, row, life, big, core, cut` (angle of the cut)`, on` (`on`: the hero is the one who is struck) |
| `from`, `hit` | On effects, camera, dark, flood and the drawings of the enemy: what the line hangs on, for the app. The film does not need them. `links.py` fills them in when the sheet leaves them open: look at what it chose, and say it yourself where it is wrong. A `glint` without a place sits on the tip of the weapon |
| `gives` | Only for an ability without hits, and there needed: the second at which its heal or shield comes. An effect that shows it says `"gives": true` |
| `freeze`, `shake`, `camera`, `dark`, `flood` | the stop, the shake, the zoom, the dark behind the figures, a color behind them |
| `giant`, `stagger`, `total` | which drawing the enemy shows (stand, windup, punch, hurt, knee; the ones between come by themselves), how far he leans, the sum at the end |

## Rules for every ability

- **The limits of R87 and R91** stand in `tools/motion/rules.json`; `check.py` measures all of them on every second picture: white, light over the field (the whole and each half alone), a layer over the whole field, cover of the enemy, his outline by color and by lightness, how long the hero is gone, words that touch. The explanation of each number stands beside it. Large effects are at the lightest a deep yellow, thin ones a pale yellow, white is only the small core of a blow.
- **The app is stricter than `check.py`. "ok" there does not mean "fits the app".** Here the 35% of light is an average over the picture and over each half. In the app (`client/Assets/Game/Impact/README.md`, T-029) it holds at **every place** outside one core of at most 12% of the field. Measured that way, the sheets here are over it in many pictures: skill 8 of 83, arts 22 of 111, true 14 of 116, super 41 of 206. Whoever builds T-160 and T-161 has to make them weaker, or the app does it by itself and they look different.
- **At a hit the enemy is a dark shape with a cool rim.** The rim is light and comes from the side of the party and from above; an even line all round him looks like a marker (T-264). What burns right behind him is darker than the rest of the fire. Of a cut that passes over him only its bright heart stays, in its own color, a little slimmer: a half clear veil turns brown on him. Neither he nor the hero is tinted or half clear.
- **The three finishes of a hero never look alike**, each has a shape, a color and an end pose of its own. For Kaeda: Arts throws a cone of fire forward; True Arts leaves a crater with one upright column; Super Arts is a dark storm of fire with white gold edges and the eleven towers on the horizon. For every hero: Arts goes **forward**, True Arts goes **up or down in one place**, Super Arts changes **the whole field**.
- **The weapon changes with the level** where the paintings show it: whole in the Arts, breaking in the True Arts, freed in the Super Arts.
- **A cut follows the path of the weapon**, at the height of the enemy's chest, and is another one each time. No cross on the same spot.
- **Whoever strikes, moves.** An enemy who hurts a hero winds up and strikes too, and the burst stands beside or behind the hero, so that the hurt drawing is seen.
- The hero is never gone for more than .30 s. Numbers never touch each other or a word.
- Nobody stops dead: coat, hair and tails arrive 2 to 4 pictures later (add-on 9.2). By code: what lies behind the body is drawn out by 5 and 3 pixels, then pushed together by 2, most at its end, for .05 s each.
- **A swing has two smears before the blow**, .03 s each: the blade bent, its tip behind, long strokes after it. The straight blade returns with the hit.
- **A ring starts one picture after the hit.** Before it, the stop holds it as a thick disc in the middle of the picture.
- **A showcase never fades into the field.** It burns up and is gone at once; both through each other is a muddle. No color shift either when a figure slides in: green and purple patches look like an error.
- **Within the first tenth of a second everybody sees whose Super Arts it is:** the whole painting stands still under its red veil, then the look jumps close, runs along the weapon up to the face, and back to the whole. While it runs, the painting is drawn out along its way, or it flickers.
- Small numbers live .2 to .5 s when many come, on six places around the enemy, and go when the great one comes.
- **Judged by eye, not measured:** that the hurt drawing is seen, that the three finishes look different, that a cut follows the weapon.
- No place of the field changes between light and dark more than three times in a second (`flash.py`). **Our film does not hold this.** Share of the field with more than three flashes in one second, film 6: skill 22%, arts 34%, true 49%, super 34%; when only changes twice as strong count: 5%, 15%, 23%, 27%. Moves of the camera count too. **Maren's film is worse** (1 January 2027, same tool): skill 31%, arts 33%, true 61%, super 53%, where Kaeda's true and super gave 47% and 28% on the same day. Her columns and lances come one after the other on the same place. All her sheets hold the limits of `check.py`; this one only the gate of the app can hold. Nobody copies this rhythm into the app: there the last gate for light (R85) holds the limit, whatever a sheet asks for.

## Into the app

### What is there

| Part | Does already | Where |
|---|---|---|
| Frame player | Plays held drawings, 24 a second for a unit, with hits, smear and effects as events; packs, memory, ArtLab | `client/Assets/Game/FramePlayer` |
| Battle view | Which pose since which tick, where a figure stands, `BattleLooks.Art` as the door for real art, holds of the clock, one guard for all light | `client/Assets/Game/BattleView` |
| Impact | Stop, shake, dark, light, sparks, push, small zoom, sounds, the showcase as a band or a whole panel | `client/Assets/Game/Impact` |
| Effects (T-029, not merged) | Charge, slash, impact, floor, screen and spray for five elements, cheap (at most 2 draw calls), at the frame that `animation.json` names; it starts the impact when the sim says "hit" | `client/Assets/Game/Effects` |

### What does not fit: the sim is much shorter

The sim gives each ability one hit and little time. The film, and the abilities we measured, take three times as long and hit many times. The picture may not decide, so the config gives them the time: ruling R92, and T-156 does it after a balance check.

| Ability of u01 | Today: ends at tick, hit at | Measured middle, s | Film 5, s | **R92: ends at tick** | **Hits at tick (share in 1/10000)** |
|---|---|---|---|---|---|
| basic | 15 (.5 s), 5 | 1.55 | 1.75 | 15 | 7 (10000) |
| skill | 25 (.8 s), 10 | 1.97 | 2.75 | 45 (1.5 s) | 9 (2090), 33 (7910) |
| arts | 38 (1.3 s), 17 | 3.17 | 3.7 | 80 (2.7 s) | 31 (405), 35 (427), 39 (451), 43 (476), 46 (501), 49 (527), 65 (7213) |
| true_arts | 45 (1.5 s), 22 | 4.62 | 3.85 | 80 (2.7 s) | 52 (7878), 59 (675), 62 (700), 65 (747) |
| super_arts | 45 (1.5 s), 22 | 5.9 | 6.9 | 150 (5 s) | 17 (298), 87 (1092), 103 (272), 106 (285), 109 (300), 112 (315), 115 (331), 117 (348), 120 (366), 122 (385), 129 (6008) |

- **The end in the sim is not the end of the picture.** The sim lets go about half a second after the last hit. The rest of the sheet (pulling the sword out, hopping back) is a tail that plays only while the unit does nothing else. That is how the film's 3.7 s become 2.7.
- The way to the enemy is not in these times: in the sim a unit walks first and `ActionStarted` comes when it is in reach. So the ticks above count from `start` in the sheet: attack .52 s, skill .34 s, the other abilities 0; struck .54 s, beaten .44 s. **Cut where the run ends**: when the hero stands before the enemy and lifts the weapon back.
- The sim can do this today without new code: `hits` is a list with shares, `durationTicks` has no upper limit in the schema. The shares add up to 10000.
- **It changes the balance.** A unit is busy longer, a fall or a stun in the middle loses the hits that are still to come, criticals are rolled for each hit, and what counts by hit counts more often. So `tools/balance` runs again, before the kits are settled (T-134, T-146). The strength of an ability stays, and what a hit gives (gauge, break) does not grow with the number of hits.
- If a number moves by a few ticks there, the sheet stretches with it. Nothing has to be drawn again.

### The data of an ability

`client/Assets/Art/Units/<unit>/Resources/Motion/<unit>/motion.json`, with `motion_parts.json` and the drawings of the hero beside it (`--drawings`), so that every build has them: 4.5 MB for a hero, packed without loss. `tools/art/post/run.sh motion u01 --out <folder>` writes it out of the very sheets the film plays (`tools/motion/scores/u01`), and refuses, in words and before it writes anything, a sheet with an unknown field, word or drawing (`score.py`) and every file the reader of the app would refuse (`reader.py`: the same rules a second time, so whoever changes one changes both). At most 12 hits (R92), 150 lines of a kind and 256 KB. The present one of Kaeda: `tools/motion/app/u01/motion.json`; a test holds it against the sheets.

```json
{ "unit": "u01", "pixel": 2,
  "drawings": { "leap": { "pictures": ["leap"], "breaking": ["leap~10", "leap~11"], "breaking_fps": 12, "guard": [-22, 130], "tip": [-6.4, 214.1] },
                "run":  { "pictures": ["run", "run_b"], "fps": 15, "guard": [-0.5, 45.5], "tip": [79.1, 76.9] } },
  "actions": { "arts": {
    "for": "u01_arts", "length": 3.7, "start": 0, "tail": 2.67,
    "hits": [1.04, 1.17, 1.30, 1.42, 1.53, 1.63, 2.17],
    "showcase": { "kind": "arts", "layers": ["cut"] },
    "body":    [{ "at": 1.02, "pose": "hit", "way": 1.15, "up": 0, "go": 0.03, "ghosts": 4 }],
    "effects": [{ "at": 1.02, "hit": 0, "what": "slash_a", "from": "enemy", "x": 0.025, "y": 0.3, "layer": "mid", "w": 0.95, "rot": -10, "for": 0.3 }],
    "enemy":   [{ "at": 1.03, "hit": 0, "pose": "struck", "for": 0.05 }],
    "lean":    [{ "at": 2.19, "hit": 6, "rot": -5, "x": -0.03, "sink": 0.03, "for": 0.6 }],
    "camera":  [{ "at": 1.76, "zoom": 1.1, "from": "enemy", "x": 0.115, "y": 0.28, "go": 0.25, "for": 0.38, "back": 0.1 }],
    "dark":    [{ "at": 2.16, "hit": 6, "much": 0.72, "color": "#24060e", "in": 0.02, "for": 0.6, "out": 0.45 }],
    "flood": [], "weapon": []
} } }
```

The actions are called as in `animation.json` and the config: `basic`, `skill`, `arts`, `true_arts`, `super_arts`, `hit` (the hero is struck), `victory`, `ko`. The last three have no `for`, no hits and no `enemy`. A field that is not needed is left out. All times are seconds of the sheet, all lengths widths of the field, `x` to the right, `y` and `up` upwards, `rot` in degrees.

| Field | Rule |
|---|---|
| `start` | Second of the sheet at which the action of the sim begins. What lies before is the run to the enemy: the walk of the sim replaces it, and the packer leaves it out |
| `hits` | As many as in the config, one after the other. The first in the list is hit 0, as in the sim; hit k of the sheet is hit k of the sim. **No number, no push, no stop, no shake comes from here**: the app does that when that hit happens. A miss has none |
| `hit` in a line | The number of the hit, counted from 0 (`"hit": 6` is the seventh). The line waits for that hit and does not come without it. `at` then says how far before or after. When it lies before (a cut begins up to .07 s earlier), the line comes with the hit and is already that old |
| Last hit | What an ability brings besides damage (a burn, a crack, a mark) lands with it (R92). An effect that shows it says `"gives": true` and hangs on the last hit, or the packer refuses. Kaeda's sheets show none yet |
| `gives` of the action | A second of the sheet, `"gives": 1.27` beside `"hits": []`. Needed when an ability has no hits in the config (a pure heal or shield), refused with hits and for `hit`, `victory`, `ko`. It lies from `start` to `length` and is the moment at which the sim brings the effects (`EffectsAtTick`: today half of `durationTicks`, rounded down; R92: as early as before). For the clock it counts like a single hit: the sheet is stretched from `start` to it, with the same limits of .6 and 1.6, and `tail` lies half a second after it |
| `"gives": true` in an effect, without hits | The line has no `hit` and waits for that moment instead. It does not come when the action was cut off before, or when nothing was brought about. `at` lies at most .07 s before it; then the line comes with the moment and is already that old. All other lines run by their `at` alone |
| Time between hits | Counted from `start`. The sheet is stretched so that each of its hits lies on the tick of the sim, evenly between two of them. A sheet that would run faster than 1.6 times or slower than .6 is refused by a test: then sheet and config do not belong together |
| `tail` | Half a second after the last hit. From here on anything else may begin |
| `body`: `way` | 0: where the figure stands. 1: at the enemy's edge, which is his middle and .68 of half his width. 2: as far behind his middle as 1 is before it. Below 1 it is a share of the way there, above 1 a share of the way through him. So it is right for every size of enemy, on every phone and in every row |
| `body`: `go` | Seconds on the way from the last place to this one, fast first; with `"ease": "in"` slow first. 0: he is there at once |
| `body`: the rest | `look` (`tense`: he trembles, `fire`: he glows), `ghosts` (so many pictures of him on the way), `smear`, `mirror`, `rot`, `punch` (how much the drawing is stretched when it comes, 1 is usual), `stiff` (coat and hair do not swing after), `swings` (they do, although `go` is 0: `flash` in the sheets of the film), `shade` (width of the shadow), `behind` (he passes behind the enemy) |
| `from` | What `x` and `y` are counted from: `enemy` (his middle, on the ground), `hero` (his soles where the body line at that moment leads him), `weapon` (its tip, out of `drawings`), `field` (the middle of the field, on the ground). `x1`, `y1`: where a comet flies to |
| `enemy` | Which drawing of him stands from `at` for so long. Between two drawings there is always a short one: `struck` or `sink`. No line: he stands |
| `lean` | He leans back by `rot`, gives way by `x` and sinks by `sink` (a share of his height) |
| `weapon` | From here on whole, breaking or freed. No line: whole |
| `drawings` | The pictures of each drawing, `fps` when it moves by itself, `breaking` and `freed` with their own speed, `guard` and `tip` in pixels of the art from the soles |
| `pixel` | So many screen pixels at 1080 wide is one pixel of the art |

**The pictures.** With `--parts <home of tools/motion>` the packer also writes every picture these lines name, from the parts the film was played from. When one is missing, damaged, empty or too small, a drawing of the hero is not 256 x 256 (R75), a group is larger than its budget, or the folder is a link, it writes nothing and says why.

| File | Holds |
|---|---|
| `motion_drawings_*.png`, `motion_effects_*.png`, `motion_showcase_<kind>_<layer>.png` | Atlases of at most 2040, sides that divide by 12. The four large shapes are 504 on their longer side, a layer is 1500 |
| `motion_parts.json` | Where each picture lies: `atlas`, `rect`, `offset` in its own `size`. A series is a list. `same_as`: a cone is the column laid down and spread, thrown stones and the edge of a crater are the stones. `by_code`: light and lines the app draws itself |
| `tones` in it | `storm` and `deep` turn the lightness of a pixel (.35 red, .45 green, .2 blue) into a color, one table for the large shapes, one for the thin ones |
| `enemy/motion_enemy_*.png`, `enemy/enemy_parts.json` | His seven drawings, as large as the film shows him, so 1 pixel is 1 pixel on a `field` 1080 wide. `soles`: at this share of their height he stands on the ground |

**No packed effect is white:** the limit of R87 is already in the pictures, a large shape is at most a deep yellow, a thin one a pale yellow. How much of the field is lit is still for the app to hold.

**One clock.** The sheet asks `fight.Clock.Time` and `PoseSince`, has no clock of its own, and so stands still in a pause and runs twice as fast at 2x. Light and showcase stay on a real clock, as in `Impact`. A cancelled action drops its sheet at once: what already flies burns out in .2 s.

**Many at once.** The film shows one hero. In a fight four act together. Proposal: zoom, flood and the dark only for the player's own Arts and above, one at a time, the later one waits for nothing and simply has no camera; body, effects and enemy always. If the enemy is struck by two, the stronger drawing wins (knee, struck, stand).

**In a fight together nothing stops** (R6), and a showcase of 1.0 to 1.55 s would hide the first hits. Proposal: there the showcase is the band only, high on the field, and the sheet runs under it.

### Cost on the phone

Counted from the files of the packer, in ASTC 6x6. The budget stands in `tools/art/post/settings.json` (`motion`), more is refused.

| | Kaeda, MB | Budget, MB |
|---|---|---|
| Large effects of an element: four shapes of 13 pictures, comet, crack, swirl, stones, towers | 5.9 | 6.5 |
| Drawings of the hero, with the three states of the weapon | .5 | 1.5 |
| Drawings of the enemy | 1.7 | 2.5 |
| Three showcases, 8 layers, loaded only for heroes of the player | 8.0 | 8.1 |

So hero and boss of two elements are about 14 MB without showcases, out of the 200 MB for a battle. Not seen on a phone. True pixels may not bear ASTC: then the drawings of the hero are 9 times as large without it, 4.5 MB.

### The cut into tickets

Each stays under 60 files.

| Ticket | What | Owns | After | Done when |
|---|---|---|---|---|
| T-156 | Abilities get the time they need: lengths and hits in the config | `config/skills.json`, limits in `tools/balance` | R92 | shares add up, balance check green, `DeterminismTests` green |
| T-157 | Reader and clock of the sheet, plain C# | `client/Assets/Game/Motion/Logic/` and tests | none | each hit of the sheet lies on the tick of the sim, at 1x and 2x, after a pause, a miss, a cancel; a wrong sheet is refused in words |
| T-158 | The packer writes `motion.json` and packs effect pictures and enemy drawings | `tools/art/post/` | none | same files twice; what a sheet names is in the pack |
| T-159 | The body on its path: way, height, ghosts, smear, looks, tail, shadow | `client/Assets/Game/Motion/` (Unity part) | T-157, T-158, T-137 | five moments of the film and of the app side by side |
| T-160 | Painted effects: the series in place of the small shapes, behind and before the figures | `client/Assets/Game/Effects/` | T-157, T-158, T-029 | the measured limits of T-029, 35% at every place, hold with all five elements |
| T-161 | Camera, flood, dark, and the enemy as a dark shape with a rim at each hit | `client/Assets/Game/Impact/` | T-157, T-029 | R91 and 35% at every place hold in the crowded fight; the last gate (R85) is asked for each change |
| T-162 | Three showcases from layers, each with its own movement (`tools/motion/showcase.json`) | `client/Assets/Game/Impact/CutIn*` | T-161 | told apart by a judge without words; each fits the beat |
| T-163 | The enemy takes part: stand, between, struck, knee; wind-up and strike | `client/Assets/Game/Motion/Enemy/`, `boss_fire` pictures | T-159 | no change from drawing to drawing without one between them |

**T-031** then is: Kaeda's drawings, sheets, showcases and the packed `u01` (after T-158). **T-032** Maren and **T-033** the giant the same way, T-033 with the drawings of T-163. **T-034** puts u01, u02 and the giant into the real fight (after T-159 to T-163). T-157 and T-158 wait for nobody. T-159 is the first moment at which Kaeda moves in the app.

## Not proved

- Everything here was seen in our own player on a computer, not in Unity and not on a phone. The sound is made by numbers and nobody has listened to it.
- The way was walked once, for one hero with a sword. For a mage, a chain and a shield the list of drawings is a plan. `lineup.py` and `sword.py` know red hair, skin and gold by their colors: others need other numbers.
- The figures of `docs/ABILITIES.md` were counted by a machine. One ability was counted again by eye.
