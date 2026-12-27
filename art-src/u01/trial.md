# The trial: which way makes our figures

Ruling R66, ticket T-030. **Written on 2026-12-26, before the first picture existed. The pass mark does not change after that.** A change needs a line here with date and reason, and stays visible.

**Closed.** The person refused the movement of all three ways, so the pictures, clips and job files of the 12 poses are not in the project. They are kept outside of it, and the names `jobs/a`, `jobs/b`, `jobs/c`, `jobs/key`, `jobs/still` and `jobs/holds.json` below speak of files that are gone or are written anew by `jobs/make.py`. What stays: this page, the ledgers and the stills. Movement goes on in T-031.

## The pass mark

A way passes when all of these hold:

1. **At least 10 of its 12 poses are usable.**
2. In them: same face, same costume, same weapon as in the still.
3. The weapon is as long as in the still, within 10%. Where it points toward or away from the viewer, it is judged by eye and that is written down.
4. The figure is as high as in the still, within 2 pixels, where the pose allows it (all idle poses, `rest`).
5. A blind judge gives 8 or more of 10 and names no existing character.
6. Scaled up, a whole unit costs at most 25 dollars.

**Usable** means: it passes 2 to 4, shows the pose that was asked for, one weapon, two arms, two legs, hands that hold, feet on the ground line, no light or slash, and is one clean pixel grid. Mending by hand is allowed up to 5 minutes a pose and is counted.

**Blind judge:** a fresh `judge` who gets only pictures: the still, the 12 poses at 100% and 400%, and the moving comparison, ways named X, Y and Z in random order. Asked: a score for each way; what is broken; "Does this figure remind you of an existing character? Which?"

**Whole unit in dollars** = (all dollars of the way, failed tries too, ÷ 12) × 50 poses, for way C also its clips ÷ 2 × 13 actions. Still and key art come on top as they were billed. Two rows: with the real number of tries, and as if every pose had needed 4.

If no way passes: the best one is not "nearly passed". Then R66 decides: 3D as a guide or for figures without a face, or a priced offer from an artist.

## The three ways

| Way | How | Jobs |
|---|---|---|
| A | A general picture model changes the still for each pose, our reader brings it to one grid. Two models are tried on the two hardest poses (`wind_up`, `hit`), up to 2 tries each. The better one makes all 12. These poses count as its first tries | `jobs/a`, `jobs/a2` |
| B | PixelLab, each pose from the still | `jobs/b` |
| C | A cheap clip shows where arms and legs go, 12 moments of it are repainted with the better model of A | `jobs/c` |

At most 4 tries a pose in each way. Every pose starts from the still, never from another pose.

## The 12 poses

Holds are frames at 24 a second (`jobs/holds.json`). The words are in the job files.

| Idle, 24 frames | Held | Attack `skill`, 20 frames | Held | On frame |
|---|---|---|---|---|
| 1 settle: breathed out | 8 | 1 lift: off the shoulder, both hands | 2 | 1 |
| 2 rise: chest up | 4 | 2 coil: turns and leans away | 2 | 3 |
| 3 tap: two fingers lifted | 7 | 3 wind_up: far back, held | 3 | 5 |
| 4 sink: fingers down | 5 | 4 strike: weapon high, foot forward | 1 | 8 |
| | | **5 hit: the long lunge, like a statue** | **4** | **9** |
| | | 6 press: the weight goes into it | 3 | 13 |
| | | 7 haul: pulls herself up | 3 | 16 |
| | | 8 rest: back on the shoulder | 2 | 19 |

**Room for the lunge:** canvas 256 x 256, feet around x 128 on line 232, figure 104 high. At the hit the hands are at about x 88 and the weapon reaches 70 further: to about x 18. Nothing comes closer than 8 pixels to the edge. With the weapon upright the top is at about y 60.

## How we count

One row for each request, also for those that failed, as soon as it is judged. Way A, model by model. Dollars come from the ledger (`run.sh status`, after `settle`), not from memory.

- **Try:** every request the seller took. Refused at the door is none.
- **Minutes:** the clock from writing or changing the words to the finished verdict, without the waiting time of the seller, which is written beside it.
- **Dollars:** billed, else what the answer said, else the list price. Which of them is written down.

| Way | Pose | Try | Model | Minutes of work | Minutes waited | Dollars, and how sure | Usable? | What was wrong or mended |
|---|---|---|---|---|---|---|---|---|

## Budget: under 20 dollars for everything

List prices from the tool's own list, compared with the sellers' pages on 2026-12-26. The first column is the plan if **every** picture needed all its tries.

| What | At most | Each | Dollars at most |
|---|---|---|---|
| Eight designs | 8 | 0.06 | **0.48** |
| Second round of designs, if the person wants changes | 8 | 0.06 | 0.48 |
| The chosen design refined | 4 | 0.11 * | 0.44 |
| Battle still | 4 | 0.11 * | 0.44 |
| A: second model on two poses | 4 | 0.18 * | 0.72 |
| A: 12 poses | 48 | 0.11 * | 5.28 |
| B: 12 poses | 48 | 0.041 ** | 1.97 |
| C: two clips of 3 seconds | 6 | 0.30 | 1.80 |
| C: 12 poses | 48 | 0.11 * | 5.28 |
| **All together** | | | **16.89** |
| Left for repairs | | | 3.11 |

\* These models bill by tokens. 0.11 and 0.18 are our own estimate: the picture itself costs 0.06 and 0.11, the thinking of the model is not known before the first bill. The tool holds up to 0.64 and 0.29 for each request until the answer says the true price.
\*\* PixelLab's example price. The tool holds three times as much until its answer says the true price. On a subscription the answer counts no dollars, 0.12 would stay held for each picture, and the 20 would not be enough. So: pay by credit, not by plan. If only a plan is sold, at most 2 tries a pose.

**Stops**

- All jobs carry a `trial` name, so the tool itself refuses everything above 20 dollars together.
- After the first 4 pictures of a model with *: if they cost more than 0.12 (0.20 for the second) on average, the tries go down to 3 in A and C before going on, and it is written here.
- fal.ai sells from 10 dollars. First 10, the second 10 only when way C is reached and the first are used up. Automatic top-up stays off.

## Order, when the keys are there

`J=tools/art/jobs/run.sh`, from the project folder, one job at a time.

1. `for n in 1 2 3 4 5 6 7 8; do $J run art-src/u01/jobs/key/key_$n.json --send; done`. The person picks.
2. If it is not design 1: `python3 art-src/u01/jobs/make.py <number>`.
3. Write the wish into `jobs/still/refined.json`, run it, the person approves. Then `jobs/still/battle.json`. If the try that is taken is not the first, its folder is changed in `references`.
4. Grid: `tools/art/post/run.sh grid <battle picture> --out art-src/units/u01/still/pixels/pixels.png`. Black shape, 200% look, review.
5. `jobs/a2` and the same two poses of `jobs/a`, choose the model, then the rest of `jobs/a`. Every picture through `grid --still`.
6. `jobs/b`.
7. `jobs/c/clip_*`, look, `$J frame` for the 12 moments (names as in the job files: `idle_tap`, `skill_hit`), then the poses of `jobs/c`.
8. Pack each way with the holds, `compare`, blind judge, the person chooses.

## Log

**2026-12-27, the eight designs.** One request each, no second try, Flux 3.1 at 2K, 1776 x 2368 pixels. 12 to 19 seconds each, from the command to the file. 8 x 0.06 = **0.48 dollars by the list price**. Not confirmed by a bill: our key may not read bills. The price page still says 0.06 for 2K. 19.52 of the 20 are left.

Seen by the agent that wrote the words. The person has not picked yet. Lengths are measured on the picture, against her height.

| | Good | Weak |
|---|---|---|
| 1 | One red arm, clear hand, reads at once | Weapon 0.57, wanted 0.95. Four rings to be seen, not five. The head looks a little like a bottle. Collar open, sleeve rolled up |
| 2 | Face, coat, red lining, both hands | Sword 0.74, wanted 0.90. Steel shows at the hilt too, so there is less left to uncover |
| 3 | Most life of all in stance and face | A whole small bell instead of half of one, looks like a bucket. The hand inside cannot be seen |
| 4 | Movement, hood, stripes | The cage hangs loose, which the words did not want: it would swing in every pose. Looks younger than 23. Nothing says fire |
| 5 | Face, colors, calm | Gong about 0.23 across, wanted 0.70: an instrument, not a weapon. Barefoot |
| 6 | Cape and posture | Blades 0.35, wanted 0.80, held in the middle. Looks like an opponent, older than 45 |
| 7 | Best weapon: one piece, clear fork. Best face | 0.81, wanted 1.05. Looks about 70, not 58 |
| 8 | Hand and shoulder carry real weight | The bellows reads as a plunger or an umbrella. A comic figure |

Hands and weapons hold together in all eight. All are dressed. None reminded us of a certain known character: one look, not the blind judge.
For all: the weapons came out too short, the colors dull, the cloth dirty, the stance quiet. That comes from our own words ("worn", "used every day", "calm"). The look is that of a western comic, not of a bright collectible hero. The person should say if that is wanted.

### Round two

**2026-12-27, four designs again, as heroes: 1b, 2b, 4b, 5b.** Asked for by the orchestrator, before the person had picked. Reason: round one looked like a grounded western comic, not like somebody a player wishes for. It comes out of the row "Second round of designs" of the budget. **The pass mark did not change.**

What changed in the words (`HEROES` and `HERO` in `jobs/make.py`): a polished anime look, clear strong colors with one main color, rim light and embers, gold trim, long cloth in the wind, large eyes, a weapon as long as she is tall, a stance with force. Out: "worn", "used every day", the plain work clothes. 4b is a grown woman of 28 in the words now. After 1b one word was changed for the others: "tailored, thick cloth" instead of "fitted", because it clung. Glow and embers are allowed in key art only, never in the battle still (R66).

One request each, 4 x 0.06 = 0.24 dollars by the list price. **All together 0.72, left 19.28.** Still no bill to be read.

| | Good | Weak |
|---|---|---|
| 1b | Weapon 0.99 of her height, one clear shape, the red arm, five hot rings, the best line in the stance | Six dark ribs around the five hot rings, to be drawn as five plain rings. Blue leads, not red. The head has a small nub at the end. Ear guards became earrings |
| 2b | Strongest first look: coat, clay bursting off, face | The grip runs on as a second pole down to the ground: must go. **Red hair, fire and a great sword are near to a known heroine of another game** (search: tall, long red hair, great sword). If picked: other hair and a sword with a plainer, blunter mould |
| 4b | Violet and orange, clear weapon, 0.98 long, cape | Her face is nearly that of 1b. A staff with a flame says mage, she fights with her body |
| 5b | Best movement, best hair, weapon seen in no other game we know | Gong 0.40, wanted 0.70. Three strong colors compete. A disc is hard to turn in small pixels, and its poses must be written anew |

Hands and faces are whole in all four, all are dressed adults. For the battle still the gold ornament has to become a few clear shapes.

### The pick, the first ten and the battle still

**2026-12-27. The person picked 2b** ("exactly the look we are going for. She has aura"); 5b and 4b are liked too, 1b is possible. No refining: she is approved as she is. The pass mark did not change.

**Classic heroes a to d** (fighter, tank, healer, witch; 4 x 0.06): accepted as candidates for other units. The tank was then made anew three more ways (slim knight with a huge mace, giant with a spiked ball, giant with that mace) until the person asked for a giant with one massive shield and a fist: `key_b4`, with level bands `key_b4b`. Six more key pictures for the first ten, one try each, and the healer repaired (she had three hands) and given a crystal in place of the bell (R74). Who comes near whom: `../style.md`.

**Battle still, 4 tries of 4** (0.31 dollars, as the answers said):

| Try | How | Rows with the sword | Verdict |
|---|---|---|---|
| 1 | Key art and words | 209 | Drawing right, pixels twice too fine |
| 2 | The same, "two fifths of the picture" | 157 | Still too many, head too small |
| 3 | Key art and our size guide | 104 | Size and face right, sword too thin |
| 4 | The same, broad sword painted into the guide by script | 104 | **Taken** |

The reader lost the green of her eyes, because it kept the 48 colors used most. Repaired in `tools/art/post`, with a test.

**The three finishes** (coarse 62 rows 0.08, smooth 0.07 dollars) in the real fight picture of the app: `finishes/`, made by a script, because the Unity editor is not on this machine. **The person picked B**, 104 rows: "perfect, the source of truth for our entire app" (R75).

## The trial of the poses, 2026-12-27

**Way A is the best of the three, by the eye of the agent that made them and by the blind judge. The person saw the moving films and refused the movement: "not horrible, but not good". So no way is taken.** No more poses are made or repaired. The stills stay, a new way for the movement is being worked out. The pass mark did not change.

| Blind judge, of 10 | A (his Y) | B (his X) | C (his Z) |
|---|---|---|---|
| Same person | 8 | 3 | 8 |
| Same sword | 8 | 2 | 2 |
| Hands, eyes, feet | 6 | 3 | 6 |
| Clean pixels | 8 | 3 | 5 |
| Weight and wind-up | 7 | 6 | 6 |

By point 5 (8 or more) A does not pass either: 6 for hands and feet, 7 for weight. No single known character was named. His words are in `review.md`.

| | A: picture model | B: PixelLab | C: clip as guide |
|---|---|---|---|
| Usable | **12 of 12** | 0 of 3 | 4 of 12 |
| Tries | 23 | 3 | 15 and two clips |
| Dollars in this trial | 1.98, second model 0.58 more | 0 (27 of 40 free generations) | 1.33 and 0.60 for the clips |
| Whole hero, 50 poses, with these tries | **8.26** | 2.05 for one try each by the price list; what a usable one costs is not known | 9.44 |
| The same with four tries for each pose | 17.24 | 8.20 | 21.62 |
| Waiting for one picture | 31 seconds | 33 seconds | 30 seconds, the clip of the attack 1.6 minutes |
| Whole hero, waiting only | about 50 minutes | about 30 minutes for one try each | about 30 minutes for pictures, 20 for 13 clips |
| Same face, coat, sword | Yes | No: 13 to 21 colors come back, eyes and hands break | Face and coat yes, sword no |
| Movement | Clear key poses, weight in `hit` and `press` | Widest lunge | Real movement in the clip, poses follow it |

How sure: dollars of A and the pictures of C are what the answers said, the clips are list price, nothing is billed yet. The time for looking and wording was not clocked for each try. It comes on top of the waiting and is not known.

**Length of the sword in A, points 3 and 4 of the pass mark:** read off the enlarged pictures by eye, pommel to tip: 105 pixels in the still, 99 to 112 in the attack poses, so within 7%. The bare tip, which the script finds, is 26 to 31 against 28. **The script knows only that tip as the weapon and cannot check the whole length**, because clay and gold are also colors of the coat. Height: 102 in the still by the script, 100 to 102 in idle; `rest` by eye, because the sword over the head fools the script (it says 117).

**Why A should get cheaper:** 11 of the 23 tries failed, most of them while the words were being found: no numbers of rows, "she is as large as in picture 1", the weapon told as the hand of a clock, and in idle poses clearly bent knees and moving cloth, or nothing changes. If the next hero needs one and a half tries a pose, he costs about 6.50. That is an assumption until he is made.

**B again?** The trial gives no more than one picture more. The edit model takes 9 generations for one picture of 256 x 256. Its terms (2026-10-30) allow commercial use and make no difference for free generations. Its skeleton model was not tried.

**What C is good for:** the attack clip shows timing and how the coat swings. Worth looking at before the words of a new attack are written. As a guide picture it brings its own faults along.

**Reader repaired on the way:** a rim of slate on magenta looked like eye green with some screen, so a green line ran along the sword. A cell at the rim now only takes colors that the still has at its rim. With a test.

| Way | Pose | Try | Model | Minutes waited | Dollars, and how sure | Usable? What was wrong |
|---|---|---|---|---|---|---|
| A2 | hit | 1 | gpt-image-2.6/sunburst/edit | 0.8 | 0.292, list price | No: weak grid, short sword |
| A2 | wind_up | 1 | gpt-image-2.6/sunburst/edit | 0.8 | 0.292, list price | No: no pixel grid |
| A | hit | 1 | nano-banana-3/edit | 0.5 | 0.092, reported | No: stands too upright, tip points up |
| A | wind_up | 1 | nano-banana-3/edit | 0.7 | 0.100, reported | **Yes, taken** |
| A | hit | 2 | nano-banana-3/edit | 0.3 | 0.077, reported | No: drawn anew, smaller, on another grid |
| A | lift | 1 | nano-banana-3/edit | 0.4 | 0.075, reported | **Yes, taken** |
| A | coil | 1 | nano-banana-3/edit | 0.5 | 0.090, reported | **Yes, taken** |
| A | hit | 3 | nano-banana-3/edit | 0.6 | 0.092, reported | No: tip still points up |
| A | strike | 1 | nano-banana-3/edit | 0.5 | 0.085, reported | **Yes, taken** |
| A | press | 1 | nano-banana-3/edit | 0.5 | 0.088, reported | No: drawn smaller |
| A | haul | 1 | nano-banana-3/edit | 0.5 | 0.088, reported | **Yes, taken** |
| A | rest | 1 | nano-banana-3/edit | 0.5 | 0.088, reported | **Yes, taken** |
| A | settle | 1 | nano-banana-3/edit | 0.3 | 0.073, reported | No: hardly differs from the still |
| A | rise | 1 | nano-banana-3/edit | 0.3 | 0.072, reported | No: hardly differs from the still |
| A | tap | 1 | nano-banana-3/edit | 0.4 | 0.075, reported | No: only two fingers move |
| A | sink | 1 | nano-banana-3/edit | 0.5 | 0.083, reported | No: hardly differs from the still |
| A | hit | 4 | nano-banana-3/edit | 0.7 | 0.098, reported | **Yes, taken** |
| A | press | 2 | nano-banana-3/edit | 0.7 | 0.098, reported | No: one gold band is missing |
| A | settle | 2 | nano-banana-3/edit | 0.5 | 0.086, reported | **Yes, taken** |
| A | rise | 2 | nano-banana-3/edit | 0.6 | 0.083, reported | **Yes, taken** |
| A | tap | 2 | nano-banana-3/edit | 0.5 | 0.079, reported | **Yes, taken** |
| A | sink | 2 | nano-banana-3/edit | 0.7 | 0.101, reported | No: the free hand jumps to the grip |
| A | sink | 3 | nano-banana-3/edit | 0.4 | 0.080, reported | No: sad face |
| A | press | 3 | nano-banana-3/edit | 0.8 | 0.097, reported | **Yes, taken** |
| A | sink | 4 | nano-banana-3/edit | 0.5 | 0.083, reported | **Yes, taken** |
| B | wind_up | 1 | edit-image-pro-flash | 0.6 | 0.000, 9 free generations | No: guard gone, eyes no longer green, one hand on the weapon |
| B | hit | 1 | edit-image-pro-flash | 0.6 | 0.000, 9 free generations | No: strongest lunge of all, but hands and sword fall apart, thin blade |
| B | tap | 1 | edit-image-pro-flash | 0.6 | 0.000, 9 free generations | No: 13 colors, face brown, grown taller, long hair |
| C | clip skill | 1 | wan-3.0/image-to-video | 1.6 | 0.300, list price | Moves well, invents a pattern on the sword and paints a slash |
| C | clip idle | 1 | wan-3.0/image-to-video | - (key was replaced) | 0.300, list price | Hardly moves, lifts the free hand |
| C | hit | 1 | nano-banana-3/edit | 0.6 | 0.097, reported | No: drawn larger, black pattern |
| C | wind_up | 1 | nano-banana-3/edit | 0.7 | 0.100, reported | No: black pattern, drawn smaller |
| C | lift | 1 | nano-banana-3/edit | 0.3 | 0.070, reported | No: black pattern on the sword |
| C | coil | 1 | nano-banana-3/edit | 0.7 | 0.111, reported | No: black pattern, drawn smaller |
| C | strike | 1 | nano-banana-3/edit | 0.5 | 0.087, reported | No: drawn smaller, one gold band |
| C | press | 1 | nano-banana-3/edit | 0.5 | 0.092, reported | Yes |
| C | haul | 1 | nano-banana-3/edit | 0.5 | 0.092, reported | No: no pixel grid |
| C | rest | 1 | nano-banana-3/edit | 0.7 | 0.094, reported | Yes |
| C | settle | 1 | nano-banana-3/edit | 0.5 | 0.090, reported | Yes |
| C | rise | 1 | nano-banana-3/edit | 0.5 | 0.097, reported | No: the clip lifts the free hand |
| C | tap | 1 | nano-banana-3/edit | 0.6 | 0.095, reported | No: no pixel grid |
| C | sink | 1 | nano-banana-3/edit | 0.3 | 0.069, reported | Yes |
| C | haul | 2 | nano-banana-3/edit | 0.4 | 0.070, reported | No: no pixel grid |
| C | tap | 2 | nano-banana-3/edit | 0.6 | 0.094, reported | No: drawn smaller, taps with the wrong hand |
| C | hit | 2 | nano-banana-3/edit | 0.3 | 0.072, reported | No: drawn smaller, black pattern |

"Minutes of work" is left out: it was not clocked for each try. The second model (A2) got one try for each pose, not two: it cost 0.29, gave no clean grid and drew the sword short.

**The tank (u07)** at 146 rows (R77): size guide of plain blocks by `guide/tank_guide.py`, one try, 0.096 dollars. The person: "Tank is perfect".

**The other eight battle stills**, 2026-12-27, nano-banana-3/edit, dollars as the answers said. 0.90 together, of 3 allowed.

| Unit | Try | Dollars | Taken? |
|---|---|---|---|
| u02 | 1 | 0.082 | **Yes** |
| u03 | 1 | 0.087 | No: sword a square beam, face of a man |
| u03 | 2 | 0.086 | **Yes** |
| u04 | 1 | 0.094 | **Yes**, 136 rows with the mane, planned were about 125 |
| u05 | 1 | 0.097 | No: crystal floats |
| u05 | 2 | 0.075 | **Yes** |
| u08 | 1 | 0.073 | No: letters on the seals, balls for hands, no shoes |
| u08 | 2 | 0.082 | **Yes** |
| u10 | 1 | 0.073 | **Yes** |
| u14 | 1 | 0.075 | **Yes** |
| u15 | 1 | 0.080 | **Yes** |

**One repair of a pose** (`lift`, 0.082) was already sent when the person's word came. It is not used and not in the project.

**Second round of four stills**, after the blind judge, 0.42 of 1.20 dollars allowed: u05 0.084, u15 0.101, u01 as a variant 0.074, u08 0.075 (too tall, not taken) and 0.082. All taken but that one. Why: `review.md`.

**Third round**, the person's two wishes and the painting of u15, 0.63 of 1.50 dollars allowed: paintings u04 0.078, u08 0.093 (a loose piece of chain) and 0.070, u15 0.068 (still a slit and sheer cloth) and 0.083; figures u04 0.081 (fists like drums) and 0.070, u08 0.085. Taken: the last of each.

**Fourth round**, smaller fists for u04, 0.24 dollars: painting 0.083 (front fist did not shrink by words) and 0.077 (from a doctored picture), figure 0.075 (from a doctored picture, right at once).
