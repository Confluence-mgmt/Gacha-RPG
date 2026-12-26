# The trial: which way makes our figures

Ruling R66, ticket T-030. **Written on 2026-12-26, before the first picture existed. The pass mark does not change after that.** A change needs a line here with date and reason, and stays visible.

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
