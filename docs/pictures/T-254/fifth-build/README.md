# The fifth build, 2 January 2027: first findings, half finished

Build `6b958180` (robot run 53226315171), a fresh install, 1080x2400. Team in 1-4: Pell, Halden, Oriel, Rusk. Times are of the whole play; for the film of 1-4 take away 190 s.

## After every cut-in the field is empty

**17 of 17 cut-ins in 1-4**, not 14: my first counter had missed three. All at 1x, all plain Arts, Auto was on.

| | |
|---|---|
| How long | 2 pictures without any fighter, then 2 in which they fade in like ghosts, whole from the fifth on: 0.13 s. At 207.0 it is 3 empty ones |
| What is still there | The place with its color, names and bars of the enemies, numbers, signs, buttons |
| What is gone | Every fighter, own and enemy, and their shadows and effects |
| Just before | The cut-in, which is whole until its last picture and then gone at once. At 207.0 it fades out by itself |
| Just after | The fighters stand where they stood. An enemy that had just been hit comes back as a shape of one flat color |

[All of them, twelve pictures in a row each](01-after-each-cut-in.jpg) (without 207.0 and 221.9), [three rows with 0.2 s between](02-three-rows.jpg), [film of 1-4](1-4-new-build.mp4), [3 s of it, five times slower](after-a-cut-in-5-times-slower.mp4), [1-4 in the build before, 6d4a0fe5](1-4-old-build.mp4). There everybody stays behind the cut-in and nobody is missing afterwards.

| End of the cut-in | Who |
|---|---|
| 194.33, 209.40, 223.77, 235.47, 250.00 | Halden, Long Shadow |
| 195.67, 214.87, 226.93, 241.60 | Rusk, Loud Road |
| 202.87, 217.93, 225.70, 240.27 | Oriel, Soft Dawn |
| 207.03, 221.93, 238.17, 251.87 | Pell, Tangled Up |

**The cause is in the code, and it is meant well:** `ImpactShow.ClearTheStage`, new with `82e18eb1c` ("Nothing hangs behind a cut-in"). It takes all fighters away while the panel is there (`_veil` = 1) and begins to bring them back only when the panel **is gone**, in 0.1 s (`ComesIn`). `HasPanel(_over)` also still sees the panel of the picture before, so one more picture is lost. Nothing is missing and nothing fails to load.
**A way out, not tried:** bring them back while the panel is still there, in its last 0.1 s, so that they stand there whole when it goes.

**The log of the app** has no error and no exception. Its one line for this fight: 1884 pictures, in the middle 154 ms each, the longest 409 ms, and that is this machine without a graphics card. In the game each picture counts 1/30 s, so a slow machine does not make this. There is no logcat, for this is the app for Linux.

## A tap on Home can get lost

"Continue" did not answer at 276.6 and 285.9, "Quests" not at 280.0 ([film](lost-taps-on-home.mp4)). After that I tapped "Continue" 30 times, each time after another wait: 29 worked, the one at 392.3 was lost. **In all about 4 of 35.** The button goes dark under the finger or not even that, and nothing follows.
**Each time the banner or the hero had just begun or ended its slide.** While one slides, Home has one part more (`HomePage.cs:147`). Then `Layer.Show` does not change the page, it opens a new one, and once more at the end of the slide. A finger that is down in that moment goes with the old page. Banner every 4.5 s, hero every 5.5 s: that makes about three such moments in four seconds. Not new, it is as old as the slides; nobody had met it yet.
**A way out, not tried:** keep the second part there all the time, unseen, so that the page stays the same one.

## Two faults when Arts come at once with a battle

| Time | | Picture |
|---|---|---|
| 520.1 to 521.9 | **"Last battle" lies across two cut-ins**, as a pale band over the faces of Halden and Oriel, and goes on only when the fight goes on. It stands still in the middle of its flash, because the cut-in stops the time | [03](03-last-battle-over-cut-ins.jpg), [film](last-battle-over-cut-ins.mp4) |
| 488.0 | **The second of two cut-ins is dim**, hero and panel. Halden is grey and the field shines through him, like a ghost | [04](04-cut-in-like-a-ghost.jpg) |

## Checked, and good

| | Before | Now |
|---|---|---|
| Black field at the beginning of a battle, flicks 0.1 s after it, 1x | 90 times in 60 fights (probe) | **Not in 1-4 and 1-5** (4 beginnings after another battle), and never in the probe |
| Grey box at the last blow of 1-4 | there | **Gone**, seen once |
| Heroes in each other: a pair shares more than half a body ([probe](overlap-probe.cs.txt), 30 fights for each of two teams) | 52 % and 56 % of the time | **0 %.** More than a quarter: 69 % and 75 %, now 1 % |
| The place that one still sees in 1-4 on Auto, on average | 55 % (third build), 40 % (fourth) | **60 %.** Less than half of it: 43 %, 56 %, now 42 % of the time. Another team each time |

The color itself is calmer: dark red, dark green and brown instead of bright ones, and the ruins stay there. But on Auto it is still there for nearly half of the time.

**Lost and told well:** I lost 1-5 (Auto off, my own fault). The page says what helps, "Continue" on Home says "Your books help first", "Use what I have" gives Halden 7 levels, and "To the battle" leads back. Four taps.
