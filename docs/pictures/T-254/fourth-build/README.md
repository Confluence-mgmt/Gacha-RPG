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
| 580.5, 678.5 | **The field is gone:** when an Arts comes right at the beginning of a battle, sky and ground turn flat black-brown for 2.3 s and 1.5 s. The third build had it too (561.3, 0.2 s), and I had overlooked it | [01](01-field-gone-and-grey-box.jpg), left |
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
| 697 | When a second Arts follows at once, the name of the last one slides out over the field as half a word: "nted Shield" | [02](02-strong-colour.jpg), right |

## Not looked at

A paid summon of eleven, two fingers, the other three tabs of the bag, 900x1600, the tablet.

## Would a player call it finished?

**Changed to yes:** the portal, the first touch of a fight, the way from a win to the next step. **Nearly:** the banner page. **Still nearly:** the fight, for the same reasons: the box, the black field, the sheet of color, the flash.
