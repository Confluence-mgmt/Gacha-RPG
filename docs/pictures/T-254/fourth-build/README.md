# The fourth build, 2 January 2027

Build `6d4a0fe5` (robot run 53210687506), a fresh install, 1080x2400, a mouse-like hand, nothing skipped: read by the script to Home, then played by hand to the result of 1-5 and on to the missions.
**13 min 2 s of the game: no dead end, no error in the log of the app.**
The end is missing: at 782 s the machine that plays restarted, in the missions (not because of the app, as far as I can see). So there is no report of the robot for this play (sound against picture, black moments). I rebuilt the film from the unfinished file; all pictures up to that point are there.
Films: [1, to Home](fourth-build-1-to-home.mp4), [2, from Home](fourth-build-2-from-home.mp4), [the banner page, larger](banner-page.mp4). **Times are of the whole play. For film 2 take away 372 s, for the banner page 409 s.** Taps: [taps-fourth-build.txt](taps-fourth-build.txt).
Compared with [the third build](../third-build/README.md).

## What was to be checked by number

| | Before | Now |
|---|---|---|
| Summon of eleven, from "Open the portal" to all eleven | about 40 s | **about 12 s** (175.6 to 187.8), with no tap in between ([09](09-portal-of-eleven.jpg)). This is the free one. A paid one of eleven was the next step when the machine restarted |
| Double tap on "Tap to begin" | used a skill | **Uses nothing** (207.9 and 208.1, both on the first hero): his skill stays full |
| A tap half a second after the card | | Counts (313.5) |
| Double tap on a hero in the middle of a fight (567.5 and 567.9) | | One skill is used, and the Arts stay |
| Two fingers at once | | **Not tested: the robot has one finger.** It needs a new order in the robot app, a small pull request. Shall I? |
| 1-5, gold | 2,500 against 1,000 | **The same:** "Gold earned 2,500", drops "x1,000" ([05](05-gold-and-drops.jpg)). The purse goes from 3,500 to 6,000, so 2,500 is right |

**Why the gold differs:** the first win of 1-5 also gives 1,500 gold and 3 Smith's Powder (`config/stages.json:44`), and the page "Drops" shows neither. The powder went from 4 to 7 without a word. So the first large reward of the game goes unseen.

## Gone

| Old finding | Now |
|---|---|
| "Nothing works on this unit now" over the lesson | Gone. Only "Tap Kaeda to strike the giant" stands there |
| The long portal | See above |
| A double tap loses a skill | See above |
| The scythe over the title of the equipment page | Gone. Oriel's staff still touches "Team 1" |
| "Last battle" over a cut-in, half numbers under cut-ins | Did not happen in 1-4 and 1-5 (looked at second by second) |

## Better

| | |
|---|---|
| "Continue" | With better items in the bag it leads to the equipment page first and says why. "Auto equip", "Finish", and the next battle stands there |
| "Now open for you" (747) | Clear, nothing lies over it, and a tap leads straight to enhancing. One spear from level 1 to 4 with "Use what I have": three taps |
| The heap | The fights begin free, later they still drift to the right edge ([06](06-last-battle-and-heap.jpg)) |

## Still there, the worst first

| Time | | Picture |
|---|---|---|
| 623.8 | **The grey-white box with hard edges** at the last blow of 1-4, half a second. Again not in 1-5 | [01](01-field-gone-and-grey-box.jpg), right |
| 580.5, 678.5 | **The field is gone:** when an Arts comes right at the beginning of a battle, sky and ground turn flat black-brown for 2.3 s and 1.5 s. More [below](#the-black-field-looked-into). The third build had it too (561.3, 0.2 s), and I had overlooked it | [01](01-field-gone-and-grey-box.jpg), left |
| 569 to 622, 659 to 718 | **The strong sheet of color during Arts.** 1-4: 57 % of the time (before 69), 1-5: 71 % (before 64). Not better; the finished Arts are not in this build | [02](02-strong-colour.jpg) |
| 208.0, 267.7, 313.1, 556.0, 654.5 | **The card before the fight flashes back** for one picture. 5 of 5 | [03](03-card-flashes-back.jpg) |
| 535 to 555 | Dorrin's shield hides Kaeda up to the chin | |
| 592, 692 | The band "Last battle": two lines of words, and both stick out of the red band. In the third build too, overlooked | [06](06-last-battle-and-heap.jpg), left |
| 513 | One hero: the boxes over his feet, the ground cut at the edge of the glass | [08](08-what-came-and-hero-page.jpg), right |

## The banner page where Kaeda plays her abilities (412 to 457)

**It is a real show, and the best page of the summons.** It turns to the second page by itself, plays Skill, Arts, True Arts and Super Arts one after the other against the giant, and the name of each lights up. Then it begins again. The third page shows her values at level 90.

| Time | What is wrong | Picture |
|---|---|---|
| 417 to 418.5 | For about 1.5 s the page shows only empty ground, large and from another place. Then it jumps to the fight | [04](04-banner-empty-and-cut.jpg), left |
| 424, 428, 432 | The large fire ends at the top in a straight line, as if cut with a knife. At the Super Arts it is worst | [04](04-banner-empty-and-cut.jpg), right |
| 443, 446, 449 | The four names look like buttons, but a tap does nothing. Everybody will want to tap "Super Arts" | |

## New, the worst first

| Time | | Picture |
|---|---|---|
| 769, 776 | "Starter" and "Missions" show the same five lines with the same rewards. And only "Missions" has "Claim all" | [07](07-starter-and-missions.jpg) |
| 473 | Halden stands in a frame with his feet cut off, on the platform and in the portal. All others stand free | [08](08-what-came-and-hero-page.jpg), left |
| 178 to 182 | The portal shows repeats first. So Sable comes twice without "New" and then a third time as "New", Garrick too | |
| 580.6, 681.2, 697 | The name of an Arts comes in from the left before its band is there. For a moment "nted Shield" stands over the field as half a word | [02](02-strong-colour.jpg), right |

## The black field, looked into

Films of 4 s: [1-4](black-field-1-4.mp4), [1-5](black-field-1-5.mp4). [Strip](10-black-field-strip.jpg), ten pictures a second, two rows for each.

| | 1-4, battle 2 of 3, 1x | 1-5, battle 2 of 3, 1x |
|---|---|---|
| Who ended the battle before | Pell, with a blow of his Arts (577) | Sable, with a blow of her Arts (675.5) |
| The dark of the way is gone | 579.9 | 677.9 |
| **Open field in between** | **0.6 s** | **0.6 s** |
| Black, from one picture to the next | 580.53, with the Arts of Dorrin | 678.53, with the Arts of Pell |
| Black ends | 582.8, with the next red blow of Pell | 680.0, fading, with no cut-in running |
| New pictures a second in the black | 25 of 30 | 26 of 30 |

**It is not the dark between two battles, and the app did not stutter.** That dark was over 0.6 s before. In a robot play each picture is exactly 1/30 s of the game, however long it takes to draw (`RobotRunner.cs:70`), so a slow picture cannot stretch it. The pictures that are missing to 30 are those in which a cut-in stands still. The log of the app shows no loading during the fights. One picture took long (8.8 s in 1-4, 4.6 s in 1-5); for the game that is 1/30 s too. Nobody flicked: Auto was on.
Nothing of the line is in the black. Heroes, enemies, names, bars, numbers and the cut-in stand over it; only sky and ground are gone.

**The cause, read in the code of this build and proven below** (`client/Assets/Game/Impact/Logic/ImpactShow.cs`, `Darken`, 810 to 845):
1. An Arts that has struck wants the field quite dark (`_struck[i]`, `strikeBp` 10000). Normally the color of its element lies there instead, at 80 %.
2. Its blow ends the battle. On the way to the next one the fight does not tick, so the Arts is still running afterwards, and `_struck` is still set.
3. The color is gone by then: it stays only 6 ticks after the last blow (`Flood.cs`), and the clock of the display runs on along the way. What is left is the full dark with no color: black.
4. The guard against flashes holds it back at first. The next cut-in lets it in (`Aim`, `goesAlong`).
5. A cut-in stops the fight, so the old Arts does not end, and the black stays for the length of every cut-in that follows.

**Proven without Unity:** [a probe](black-field-probe.cs.txt) plays 1-4 and 1-5 thirty times each on Auto in the logic of the fight, with the team of this play (Pell, Sable, Oriel, Dorrin). Seed 11 of 1-4 is black for 1.5 s, for example.

| Code | Black with no color, 60 fights |
|---|---|
| `6d4a0fe5`, this build | 90 times, and all 90 after an Arts that went on over the way |
| The same, with `_struck[i]` forgotten on the way (one line) | never |
| `6b958180`, the next build, as it is | never: since `ff7fe858c` no dark covers more than three quarters of the place |

It fits all that the film shows: black only after a battle that an Arts ended, the start with a cut-in, the end with the next blow or the end of the old Arts. **To make it happen in a test:** a battle whose last enemy falls to a blow of an Arts that has not ended, and in the next one another hero's Arts at once.

## Not looked at

A paid summon of eleven, two fingers, the other three tabs of the bag, 900x1600, the tablet.

## Would a player call it finished?

**Changed to yes:** the portal, the first touch of a fight, the way from a win to the next step. **Nearly:** the banner page. **Still nearly:** the fight, for the same reasons: the box, the black field, the sheet of color, the flash.
