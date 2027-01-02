# The fifth build, 2 January 2027

Build `6b958180` (robot run 53226315171), a fresh install, 1080x2400. Team: Pell, Halden, Oriel, Rusk. The quick script to Home, then by hand: 1-4, 1-5 (lost twice by hand, won on Auto), missions, mail, a paid summon of eleven, the bag.
**17 min 54 s of the game, green:** no fault in the log of the app, sound and picture 5 ms apart at most ([report of the robot](report-of-the-robot.txt)).
Films: [1, to Home](fifth-build-1-to-home.mp4), [2, from Home](fifth-build-2-from-home.mp4), [3, at 2x, summon, bag](fifth-build-3-at-2x.mp4). **Times are of the whole play. For film 2 take away 172 s, for film 3 627 s.** Taps: [taps-fifth-build.txt](taps-fifth-build.txt).
The crystals for the summon are a gift of the test server, and so is rank 20 after it. Compared with [the fourth build](../fourth-build/README.md).

## In short, the worst first

| | |
|---|---|
| **New** | After every cut-in the field is empty (known to the builder) |
| **Old, found now** | A tap is lost while the banner on Home slides, and on other pages at certain moments |
| **Still there** | "Last battle" across cut-ins. The card before the fight flashes back (4 of 4 that I measured). 1-5 hides 1,500 gold. Halden in a frame. Dim cut-ins, new or overlooked before |
| **Gone** | The black field, the grey box, heroes standing in each other |
| **Better** | The color during Arts |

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

## A tap can get lost

"Continue" did not answer at 276.6 and 285.9 ([film](lost-taps-on-home.mp4)). After that I tapped it 30 times, each time after another wait: 29 worked, the one at 392.3 was lost. So 3 of 34. The button goes dark under the finger or not even that, and nothing follows. ("Quests" at 280.0 did not answer either, but there I had tapped its lowest edge and nothing was sliding. I leave that one out, it is not explained.)

**The cause, now exact:** while the banner slides, for 0.28 s every 4.8 s, **Home is built anew in every single picture.** `Layer.SameParts` (`client/Assets/Game/Menu/Logic/Layer.cs:293`) lets only parts of the kind "art" move; a banner is a "banner-card", so a banner that moves counts as another page. Each time a new screen opens, and a finger that is down stays with the old one. With a tap of 0.08 s that is about one tap in thirteen. The hero is a picture, he may move, and his slide builds nothing. My first explanation (only the beginning and the end of a slide, and the hero too) was wrong.

**All other pages, asked at once:** the paper menu of the tests wrote down each time that a page was built anew by itself, at least 0.9 s after the last tap. Then I ran all tests of the menus with it ([what I added](listening-paper-menu.patch.txt), not in the project). 82 pages were seen. Home is the only one that does it in rest again and again. These do it once in a while, and a finger that is down just then is lost there too:

| Page | When | In how many pictures in a row |
|---|---|---|
| Home | each slide of the banner | up to 18 |
| The portal (`RevealPopUp`) | when all eleven come, just where "Again" and "OK" appear | 8 |
| A room | a player comes or goes, the countdown | 7 |
| Drops, `StrangerPage` | the page changes from counting to showing; the waiting ends | 6 |
| First session | the cards come | 4 |
| Result, the sum after many fights | **each thing that drops**, just when one wants to tap "Next" | 1 to 3, for each thing |
| Enhance and limit break, heroes and items | the words "LEVEL UP" and what the hero says, just when one wants to do it again | 1 or 2, three times |
| Ranking of the Arena | each answer of the server | 1 or 2 |

**A way out for all of them, not tried:** when a page opens anew in the place of itself, the finger that is down goes over to the part of the same name. Then no page has to be careful. For Home alone: let a banner move as a picture may.

## Faults when Arts come at once with a battle

| Time | | Picture |
|---|---|---|
| 520.1, 699.0, 1034.6 | **"Last battle" lies across two or three cut-ins** and over the faces, about 2 s, at 1x and at 2x, in 3 of 3 battles that I began with flicks. It waits with the time that the cut-in stops, once in the middle of its flash | [03](03-last-battle-over-cut-ins.jpg), [film](last-battle-over-cut-ins.mp4) |
| 488.0, 792.4, 1002.8 | **Dim cut-ins:** hero and panel are grey and the field shines through. Not only the second of two, also the very first after the way (1002.8) | [04](04-dim-cut-ins.jpg) |

## By number

| | Before | Now |
|---|---|---|
| Black field at the beginning of a battle | 90 times in 60 fights (probe) | **Never in the probe, never in 10 beginnings after another battle here:** 4 at 1x, 6 at 2x, in 8 of them flicks from 0.1 s on |
| Grey box at the last blow | in 1-4 | **Gone** in 1-4 (252.7) and in 1-5 (807) |
| Two heroes share more than half a body ([probe](overlap-probe.cs.txt), 30 fights for each of two teams) | 52 % and 56 % of the time | **0 %.** More than a quarter: 69 % and 75 %, now 1 % |
| How much of the place one sees on Auto, on average | 1-4: 55 %, then 40 %. 1-5: 71 %, then 47 % (third, fourth build) | **1-4: 60 %. 1-5 at 2x: 84 %** |
| Less than half of it is seen | 1-4: 43 %, then 56 %. 1-5: 43 %, then 57 % of the time | **1-4: 42 %. 1-5 at 2x: 30 %** |
| Paid summon of eleven, from "Open the portal" to all eleven | | **8.2 s**, all of them known heroes |
| 1-5, gold | 2,500 against 1,000 | 3,500 against 2,000: again the 1,500 of the first win are missing on the drops page. The purse is right |

## How an Arts feels now, against the third build

**It has become a fight again** ([06](06-arts-now.jpg)). In the third build a sheet of bright green, violet or red lay over everything, and the heroes stood in one heap at the right edge. Now each hero has his own place, I see who strikes, the blow is a round light on the enemy, and the ruins stay there behind a dark color. Halden's arrow and Oriel's rays are fine pictures.
**What still disturbs:** everybody vanishes after each cut-in, and there are many cut-ins: 17 in the 63 s of 1-4 on Auto, 0.7 s each, so about every fifth second of the fight is one.

## Smaller things

| | | Picture |
|---|---|---|
| 473, 622 | Halden stands in a frame on Home, in the portal and on the page of defeat. All others stand free | |
| 856 | Mail: "0 waiting" stands under three gifts that wait | [05](05-bag-and-what-came.jpg), right |
| 901 | What came: nothing says what a hero brings whom one has already | [05](05-bag-and-what-came.jpg) |
| 968 | Bag, Waking: "All units start with 5 now, so it has no use yet. Keep it." sounds like a note among us. And it says "units", elsewhere "heroes" | [05](05-bag-and-what-came.jpg), left |
| 965 | "Energy refill" is the one golden button of the bag, also with 579 of 79 energy | |

## Good

- **Defeat is told well.** It says what helps, "Continue" on Home says "Your books help first", "Use what I have" gives Halden 7 levels, "To the battle" leads back. Without books it names the stage that brings some.
- **The bag:** each thing says what it is for, and "Use" stands beside it. Four tabs, "Special" is empty and says so.
- **2x stays** from fight to fight.
- On Auto 1-5 is won in 35 s. By hand, one skill every 1.4 s and few Arts, the same team lost it twice.

## Not looked at

Two fingers (the robot has them from the next build on), 1-4 at 2x, 900x1600, the tablet.
