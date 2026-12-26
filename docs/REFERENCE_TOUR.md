# The tour: how every screen is built and how one leads to the next

The person's own recording of the reference game, 7:37, sent on 2026-12-26 as the "ultimate reference point" for how our game feels to use: the same build, screen by screen, with our own pictures, characters and names (ruling R59). This file says it in words and numbers. `docs/REFERENCE_SCREENS.md` says what good looks like.

**The file:** `/home/user/gs-reference/30_full_tour.mp4`, outside the repo, 508 x 880, 30 pictures a second. Look at your screen in it before you build: `ffmpeg -ss <second> -i <file> -frames:v 1 <temp folder outside the repo>/x.png`. It shows other players' names and characters of other owners: never write one down.

## What "the same" means (R59)

| The same | Always our own |
|---|---|
| Which screens there are, what is on them, where it stands, how large it is, what is first | Every picture, figure, frame, ornament, icon and logo |
| The way from screen to screen, and how many taps it takes | Names, sentences, words in `/strings` |
| How a tap answers, how things come and go, how long it takes | The drawing of an effect, sounds, music |
| What color means: orange does something, blue is calm, green opens or buys, red counts or warns | The exact colors, letters and materials |

So: put both screens beside each other. Every thing has its partner in the same place. No picture, frame or word is theirs.

**This file wins over the layouts of the design add-on** (its 2 "Beat", 5.1, 5.3 and 6.1), over `docs/design-reference/` and over layout lines in tickets written before R59. It does not touch: the rules of play, the server, portrait, safe areas, text as real text (never inside a picture), 4.5 to 1 contrast, touch size, prices and chances shown openly, and what the law asks for.
**Small helps stay** when nothing moves for them: claim all, search in a list, old and new value, where a missing thing comes from. **In battle** at most 8 numbers and 5 status signs a card stay (add-on 6.3 and 6.5): theirs hide the fight.

**What we do not have yet gets no button.** Its place stays free, so nothing moves on the day it comes: expedition, crests, food, tower, side stories, second pass, outside links. No "coming soon".

## The canvas

Numbers are for a canvas 1080 wide. The recording is then 1871 high, a short phone. Everything fixed at the top keeps its distance from the top safe area, everything fixed at the bottom from the bottom one. The space between grows: in lists more rows, on Home more figure, in battle more field. On a tablet the canvas stays in the middle and the background goes on. Read from pictures by eye: give or take 8.

## On every menu screen

| Part | Left to right | Top to bottom |
|---|---|---|
| Top bar | 0 to 1080 | 0 to 225 |
| Name plate | 30 to 425 | 38 to 88 |
| Gold, then crystals | 625 to 895, 905 to 1065 | 38 to 88 |
| Player rank: word, number, bar, XP to the next | 5 to 415 | 120 to 200 |
| Emblem of the player, in the middle, over both rows | 415 to 660 | 10 to 230 |
| Energy: word, time to the next, bar, "12/119" | 650 to 1065 | 120 to 200 |
| Title plate, right end cut at an angle | 0 to 640 | 255 to 337 |
| One extra button beside the title | 680 to 1075 | 230 to 340 |
| Content | 0 to 1080 | from 355 |
| Back, an arrow shape, over the content | 17 to 220 | 1548 to 1648 |
| The one main button, orange, wide | 300 to 780 | 1523 to 1655 |
| Six tabs of 180: Home, Units, Equip, Shop, Summon, Menu | 0 to 1080 | 1680 to 1871 |

- A tab is a painted picture with its word at the foot. A small flag above it can say one thing (sale, free pull). On Home its own tab changes its picture.
- The player taps a tab from anywhere, also from deep inside. Only battle, the reveal and waiting have no tabs.
- Quest places have their own bar instead: five round buttons (Home, World, daily shrines, side stories, Exploring or Schedule), and no top bar, only a name plate in the middle.
- Pop-ups: nearly the full width, the title in a glowing pill, the way out in the middle at the foot. Blue closes, orange or green does. The screen behind goes dark and stays.
- A second pop-up may lie over the first. The first stays visible at the edge.

## How it moves (seconds, measured in the recording)

| What | How |
|---|---|
| A tap | At once a ring of light at the finger, growing and gone in about 0.35. The button goes dark while it is held |
| To another menu page | The old content slides out to the right in 0.2 while title and buttons change. Top bar and tabs stand still. The new content comes when it is there |
| A list | Its rows come in from the right, one after the other, about 0.05 apart, all there after 0.3 |
| Between menu and quest places | Short fade through black: 0.15 out, 0.2 in |
| Pages inside one screen | Swipe or arrows left and right, dots show which |
| Waiting | A small spinning sign with a word over the dark screen, only when it takes longer. Ours shows the shapes of the content too |
| Rewards taken | They fly out of the list up to the counter, and the counter runs up |
| Win | The last hit, 2 to 3 of the party standing, then the letters of two words spin in from below left: 0.6 until they stand, a flash with rays in the middle, stays 1.2, leaves letter by letter |
| Arts cut-in | Streaks 0.15, the figure in 3 colored ghosts that become one 0.2, a flash 0.15, still for 0.8 with the name in a band at the foot, streaks out 0.25. About 1.6 in all |
| True and Super Arts | Same build, the picture larger and moving, the name grows |

## The way through the game

```
Home ─ Quests ─ (first the newest stage list, back leads to its chapter, then the map) ─ Stage ─ Alone or together ─ Prepare ─ Battle ─ Result 1 ─ Result 2 ─ stage list
  ├ Exploring (events, giant bosses, materials, training) ─ stage list ─ the same way
  ├ Arena   ├ Town (forge, alchemist, guild, arena, shrine, diner, mines ...)   ├ Join a room
  ├ Raid    ├ Missions, starter missions, event   └ Gifts, news, items
Tabs: Units ─ team, equipment, growth, list │ Equip │ Shop │ Summon ─ banner ─ reveal │ Menu
```

## Screen by screen

The seconds are the place in the recording.

### Home, 0 to 20 and 290
| Part | Left to right | Top to bottom |
|---|---|---|
| The chosen figure, whole screen behind everything, its effect round it. A team member changes places with it after a while or by a swipe. A tap shows its name, level and values on a dark band for 2 to 3 s | 0 to 1080 | 225 to 1290 |
| Banners that change by themselves, end date in the corner, dots below | 0 to 538 | 244 to 404 |
| Gifts, news, items: three small pictures | 666 to 1077 | 230 to 340 |
| Round button: starter missions | 21 to 241 | 460 to 680 |
| Round button: pass | 35 to 198 | 907 to 1056 |
| Flag at the edge: missions | 0 to 290 | 1098 to 1222 |
| Round button: event missions | 857 to 1056 | 524 to 730 |
| Round button: expedition (after launch) | 865 to 1056 | 758 to 935 |
| Card: the current event, days left | 772 to 1049 | 978 to 1261 |
| Raid, an arch over the big button, with its state in one line | 305 to 751 | 1105 to 1254 |
| **Quests, a circle, 354 across, middle at 531, 1417** | 354 to 708 | 1240 to 1594 |
| Arena, Exploring: left and right of it | 0 to 361, 695 to 1063 | 1275 to 1434 |
| Town, Join a room: below those | 0 to 361, 695 to 1063 | 1474 to 1637 |

A red sign with "!" sits on a button only when there is something to take.

### Gifts 16, news 20, items 24
- Gifts: two tabs (new, taken), rows, page count, Close left and Claim all right.
- News: rows of label, date, picture, sentence, Details. Two buttons at the foot.
- Items: four tabs (item, key, ticket, special). Row: picture in a frame, name, how many, one or two lines, Use on the right.

### Missions 44 and 50
Banner, then rows: reward picture with its count, sentence on a stripe, count below, GO! on the right that leads to the place. Taken ones behind a button at the top right.

### Raid 89 to 99
Title with what a try costs. Two tabs (points, highest damage), three small ones (best, friends, you), rows with portrait, place, name, count, score. The first three have crowns. The own row stays in its own color under the list. Two large buttons side by side: start one, join one, each with one line of help. At the foot rewards left, exchange right.

### Stage list 104, 131, 277
Banner of the event with its currency and an Exchange button beside the title. Row: name, three shields for the goals, a magnifier for details, alone or together, stars for difficulty, one sentence, number of battles, energy. NEW or COMPLETE on the edge above. Harder ones are red, normal ones blue. The hardest stands first. Story button at the foot.

### Chapter 106, map 110
Chapter: five wide pictures below each other with NEW or COMPLETE. Map: a painted world to drag in all directions, clouds over what is far, an emblem with its number and place for each chapter, plus and minus bottom left.

### Exploring 120 to 131
Four tabs with a red count of what is open. Wide banners, 971 x 234, one every 273, from 57 to 1028. Label top left, days left as a red flag top right. A banner goes dark while held. The place on the list is kept when the player comes back.

### Alone or together 135, not enough energy 139
Two large picture cards side by side, 443 wide: play alone, open a room. Energy under each. Help banner below. Too little energy: a dark sheet with the items that fill it, Use on each, Cancel. After Use the player is where he was.

### Prepare 146
Stage name with stars and the magnifier. The four figures on lit platforms, 271 apart, level and Luck on each, LEADER on the first, arrows and dots for other teams (361 to 836). A large shield in the middle: Manage Equipment (390 to 687, 836 to 1127), with Auto team left, Save and Load right, then the last team. A band (1176 to 1396): item, food (after launch), energy. **Battle** with a tick for Auto beside it.

### Before the fight 151, fight 155 to 243
| Part | Left to right | Top to bottom |
|---|---|---|
| Black screen: difficulty in stars and the stage name between two lines, 2 to 4 s while it loads | all | middle |
| Loot so far (chests, crystals, gold), Menu | 226 to 836, 883 to 1077 | 14 to 85 |
| Field, enemies left, party right, a loose two by two | 0 to 1080 | 0 to 1085 |
| Time to the boss's next big attack: a ring that empties green, yellow, red, with its sign above. A lock while the boss cannot | 495 to 595 | 155 to 315 |
| Boss: round portrait | 35 to 128 | 960 to 1060 |
| Boss: name, health bar with marks, its states above | 135 to 1035 | 995 to 1023 |
| Boss: five orbs, then BREAK and its bar | 135 to 360, 425 to 970 | 1030 to 1072 |
| Auto | 907 to 1066 | 921 to 985 |
| Four cards, 255 wide, 271 apart: face, states over its foot, element, health with number, skill bar. The word for the Arts level breaks out at the top | 3 to 1077 | 1091 to 1372 |
| Three rows of four items, 238 x 132, each under its card: colored when ready, dark with a bar when not. Target sign top left, name at the foot | 10 to 1070 | 1382 to 1821 |

- The party walks in, a circle of light under each. Then what the team brings is written in green over them.
- Between two battles: gold and chests fly into the counters, the light goes down, a line from START to LAST BATTLE with a mark that moves (162 to 164). Then LAST BATTLE in large letters over a red band for a second, and the boss's rules in up to four short lines (we: two).
- Every item says its name in a small plate over the one who uses it. Color of the plate is the element.
- The place goes dark, or one color, behind an Arts. The controls never leave.
- A card burns red when its Arts goes off, violet at the higher level, until the effect is over.

### Results 253 to 274
1. Over the menu frame: RESULT, stage, time, three goals with a shield and their reward, all done in gold, then gold and XP running up, the rank bar, NEXT at the bottom right. A tap ends the running up.
2. Drops: closed chests land one by one, then open into pictures with counts. Below, the Luck bonus. A strip "Total" with what the player now holds. At the foot: **Again** (green) with a tick for Auto, **OK** (orange), Details (blue).
3. Details: four tabs, damage, damage taken, healing, Break. A row a unit with portrait, number, bar, the best first with a crown.

### Schedule 280, side stories 285 (after launch)
All events by day, with ticks for each kind. Side stories: a list of banners.

### Town 296 to 310
A painted place, wider than the screen, in three pictures side by side, arrows left and right. Houses with a name plate are the buttons, a red sign where something waits. Birds, smoke and light move. No top bar. Ours: forge, alchemist, guild house, arena, shrine for exchanges. More houses come later.

### Units 313 to 383
Same head as Prepare. "Your support unit" beside the title. Below the shield two columns of large buttons (35 to 524, 560 to 1049): enhance and Luck, evolve (1131 to 1307), limit break, unit list (1335 to 1512), each with a line that explains it. Then three small ones (1542 to 1651).
- **Equipment 317:** the four columns stay, below each: save, values with the bonus in a second color, three items. Foot: Auto equip, **Finish**, Reset. Tabs go dark. The columns are those of the fight.
- **List 367:** five portraits a row, 205 apart, element at the edge, level, team flag. How many of how many beside the title, then label, filter, settings. The filter opens above the list: highest rarity, element, search, favourites, and works at once.
- **Growing 332 to 362:** values left with old and new and MAX in orange, the figure right on a platform, a bar with steps, five places for material, cost in gold, the main button. It is dull and says what is missing until all is there. After it: a flash on the figure, the name of the step in large letters, the figure says a sentence, each value and step runs up one by one.
- **Choosing material 334:** a grid, "Selected" over what is chosen, Set at the foot counts along.

### Shop 386 to 393
Above, instead of the top bar: more room, restore, paid and free crystals apart, plus. Then groups, each with its name in a pill and one wide offer that swipes sideways to the next: picture, what is inside, how often, end date, price.

### Summon 394 to 450
- **List:** wide banners, the newest double as high, end date above the right corner, a green flag for trying the unit out. Ticket banners show how many tickets are there.
- **Banner:** a stage of 1080 x 754 (383 to 1137) that changes by itself and by arrows: the poster, **each new unit showing its Skill and every Arts live** with their names, its values, then again. Dots. Places left and crystals held. A row: the paid pull (red), the exchange counter, paid and free crystals. A row: one pull, eleven pulls, both gold (1391 to 1520). Foot: Back, end date, Details with all chances.
- **Trying out:** a free fight with that unit.
- The reveal is not in the recording: add-on 8.

### Menu 454
One column of wide buttons, 700 wide, 190 apart: player, friends, help, options, auto sell, login rewards, moving the account, gift code, support, deleting personal data.

### Expedition 55 to 82 (after launch)
Rewards that pile up over time, a button that takes them all, growing four units and four items over hours, helped by material for "at once".

## Not in the recording
Summon reveal, login rewards, first start, room lobby, chat and arena fight. For chat and arena see `docs/REFERENCE_SCREENS.md`, for the reveal add-on 8.
