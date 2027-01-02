## T-261 Items are painted

**User:** What I win looks like a thing I want to own, and not like a sign for it

**Lane:** serial

**Read:** This file, rulings R115, R116, R120, `art-src/units/menu/still/signs_3/level-0-1/asset.json` (the sheet horn and vial come from), `client/Assets/Art/UiKit/Paint~/things.py`, `tools/art/jobs/README.md`

**Borrows:** The painted sheets of the kit and the code that cuts them (`Paint~/look.py`), our own signs as guide. Nothing is fetched

**Owns:** `art-src/items/`, `art-src/units/items/`, the part "items" of `tools/art/jobs/north_star.json`, `tools/art/jobs/artjobs/items.py`, `tools/art/jobs/tests/test_items.py`, `tools/art/post/tests/test_painted_items.py`, the pictures of the things listed below in `client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/` and `client/Assets/Game/BattleOverlay/Resources/Looks/Plain/Pictures/`, `Paint~/things.py`, `client/Assets/Game/Menu/Tests/Logic/ThingsTests.cs`, `docs/pictures/T-261/`

**Stays out of:** gold, crystals, books, lantern, heart, star, chest (painted already), the signs of states and buttons, the pages that show things

**Blocked by:** none

**Done when:**
1. Each thing of sheet 1 is painted in the hand of horn and vial, held beside them by a judge who does not know which are the measure
2. No two things a player can hold have one picture, an old and a polished one neither -> `ThingsTests`
3. All can be told apart at 48 pixels: the distance of each pair is measured, none is closer than the limit, and a judge names each at 48, 96 and 300
4. Clean cut-outs: no ground left, nothing missing, each with its planted fault
5. The tool buys exactly this list, within its sum, its tries and its fingerprints, and refuses everything beside it

**Must-hold:** No purchase before the ruling (R123) and the word of the orchestrator: one buys at a time

**Notes:**

**What a player sees in the first 15 minutes** (from `config/`: drops of 1-1 to 1-6, first giant, gifts, missions, shop; the sizes from the pages, glass 1080 wide). Painted already: gold, crystals, training notes, ember, token, bond stone, vial, horn.

| | Thing | When | Largest |
|---|---|---|---|
| 1 | Breach Spear | Always in 1-1, the lesson about items, on a button in every fight after | 600 in a summon, about 180 among the drops |
| 2 | Storm Glass | Always in 1-1, then as above | the same |
| 3 | Smith's Powder | 4 of 10 wins from 1-2 on, always for 1-5, missions, shop | about 180 |
| 4 | Giant Fragment | Every second win over the first giant | about 180 |
| 5 | Warding Seal | 1 of 10 in 1-6, the forge, summon | 600 |
| 6 | Five whetstones | The shop, open from 1-3; the page of an item | 140 |
| 7 | Three seeds and their great ones | The page that makes a hero stronger | 140 |
| 8 | Cracked Mirror, Yoke Hammer | Summon of items; the giant of later | 600 |
| 9 | Shard, prism, heartstone in five elements | The page that evolves | 140 |
| 10 | Rope Strand | The event from 4 January | 140 |
| later | Ingot, acorn, button, nails, ribbon, sheet, raid core | Other events, guild, raid | 140 |

The smallest place of all is 52 (what a hero wears).

**Two things with one picture (R120), today:** old, plain and polished of each weapon share one, 17 things with 7 pictures. They differ by their name alone. To be made by code: old is dull, scratched and mended, polished shines. Shop and summon show them side by side. Closest pairs at 48 of the 63 pictures: fire and light shard (11.1 of 255), the great seeds (12 to 14), water and earth shard (12.6).

**20 paintings are enough for about 50 files:** one fragment, one seed, one whetstone and three stones are painted gray, and our code gives them color, badge, crown and sign, as `things.py` does now.

**The way, measured:**
- Horn and vial are two of twelve signs on **one sheet** of Flux 3.1, 2K, .06 dollars (`signs_3`, 27 December). So this way is proven for just this hand.
- **The ground is green, not blue.** In 7 of the 20 things blue is a color of their own: ribbon 68%, storm glass 56%, hammer 38%, core 32%, mirror 29%, spear 16%, seal 10% of their pixels, and a little in the whetstone. Green is in the seed alone, and that is painted gray. Horn and vial came off green too.
- At 12 on a sheet each thing is about 430 pixels high: sharp up to 300, and for 600 in a summon a little soft. If that is seen, the five things to wear are painted once more alone.

| Way, list price | First 12 | All 20 | All with every try used |
|---|---|---|---|
| **Sheet, Flux 3.1 edit, 2K** | **.06** | **.12** | .36 |
| Each alone, Flux 3.1 edit, 1K | .36 | .60 | 1.80 |
| Sheet, Sunburst, 2K | .35 | .70 | 2.10 |
| Each alone, Sunburst, 1K | 3.50 | 5.80 | 17.50 |

**Limit: 1 dollar for everything (R123).** Three tries for each of two sheets with Flux (.36), one sheet with Sunburst if Flux does not hit the hand (.35), nine single things at .03 for what fails alone (.27): .98.

**First try:** sheet 1 and nothing else, with the guide and `signs_3` going along. Then cut, laid beside horn and vial, and judged blind. Only then sheet 2.

**Words, plans, tool (R123, before any purchase):** the words stand in `art-src/items/words.json`, the plans come from `art-src/items/guide.py`, the door is `tools/art/jobs/artjobs/items.py` (README there, "Twenty painted items"). A passed sheet 1 is written down as its fingerprint under `passed`, in a reviewed change; until then sheet 2 is refused.

**Cut-out:** `art-src/items/cut.py` takes things off green, apart, and measures ground, holes, faded places, leftovers, border and loose pieces, each planted in `test_painted_items.py`. On the real sheet that horn and vial come from all are 0, but 54 half clear pixels in the glass of the vial.

**By eye, each time** (`look.png` beside the cut things, enlarged, red where green was taken out): patina on tinker button, gold seal, raid core and giant fragment, green reflections in cracked mirror and storm glass. Green that belongs to a thing is taken for ground, and no number tells. Things of both sheets are laid beside each other at 48, shard, prism and heartstone above all.

**The two judges, tried on the signs of today** (`art-src/items/pages.py` makes the pages and holds the questions; no name or word on them says what is hoped for):

| | Signs of today, with horn and vial among them |
|---|---|
| Sorted by the way they are painted | Three groups: horn and vial alone; spear, glass, seal, mirror and hammer; all others, "look like placeholders" |
| Weakest | Seed, shard, fragment |
| Named at 48 | 14 of 14 rightly or nearly, the seed as a gray fruit. Shard and fragment could be mistaken for each other, next ingots and whetstone |

Sheet 1 passes when the first judge puts the new things into one group with horn and vial, and names no fault that is seen at the size of the game; and when the second mistakes no two for each other at 48. Gray things are judged as forms: their color comes later.

**Sheet 1, bought 2 January 2027, first try, .06 dollars: passed.** Fingerprint `4edfe87f12d0...`.

| | |
|---|---|
| First judge, hand | All 14 in **one single group** with horn and vial. Best: vial, hammer, horn, close behind the storm glass. Weakest: seed, fragment, shard, which are gray for now |
| Second judge, 48, 96, 300 | Every thing named rightly or nearly. Nearest at 48: shard and fragment, "only mildly" |
| Said of the cut | Grains of the gold dust with a green rim: the cut was at fault. Gold mixed with green turns olive, and no number saw it. Now `olive` does, planted in the test, and grains under 60 pixels fall away |
| By eye, painted beside cut | Glass, rock and seal the same. The mirror lost a little green reflection, no mark is left |

Before and after at 144 and 48: `docs/pictures/T-261/3-sheet-1-before-and-after.png`. Left to see: the seed has corners in its outline, the mirror can be read as a magnifying glass, the bolt in the storm glass lies a little on top.

**Sheet 2, bought 2 January 2027, first try, .06 dollars: passed.** Fingerprint `e5ae31b6c051...`. First judge: all 22 with horn and vial in one single group, no leftover ground. Spent for all twenty: **.12 of 1 dollar**.

**In the app:** `art-src/items/into_app.py` makes 54 pictures out of both sheets. No model: colors, badges, the crown of our own badge (`icon_masters`), a cross cut out of the painted whetstone, shade where one thing lies on another.

| Five fresh judges on the colored ones, at 48 and at 192 | What was done |
|---|---|
| Two stones and the giant's fragment of one color: "a real risk in a game" | The fragment stays gray rock, its cracks glow in the color |
| Two stones and three on a stand: "I could really mix these up" | The heartstone wears the crown, as the great seeds do |
| Blue and violet rock: "at a quick glance" | The glow has full color and is no longer nearly white |
| One stone and two: "seen alone I would not be sure" | The shard is a splinter, clearly smaller |
| The last one, all stones | "I would not really mix up any pair in a game with normal sight" |

**What holds it** (after the review of 2 January 2027, which found that no test of these pictures ran in the full check, nor those of Kaeda's showcases):
- `tools/art/post/every.py` finds every `test_*.py` by itself, each in a process of its own. A file that runs no test, or lies where nobody looks, is red (`test_every.py`).
- `tests/pictures/test_items_in_the_app.py` looks into the real files, in the part `config`, which fetches them. Skipped is red there. The files are those of the script; no two of 67 things are closer than 12 of 255 at 48; both sheets are cut clean.
- `art-src/items/shown.json`, by hand: which id has which file, and which painted thing is in it. `ThingsTests.EachPaintedItemShowsWhatTheListSays` asks the app, the test above looks into the picture, under color, badge, crown and sign. Shard and prism swapped in the script are found (planted).

**600 pixels** (an item in a summon): a little soft, and so is the vial. That is the file of the app, 240 wide, not the painting: at 480 it is sharp. No single repair is needed for it. A larger file would cost memory and is a decision of its own.

**When an earth giant comes:** the green earth fragment would be mixed up with the green prism (the review). No giant of earth exists yet and nobody holds it (`nobody_holds_them_yet` in `shown.json`). Its fragment needs another look before it is given.

**Left to see:** somebody who sees red and green alike has the badge alone, and flame and drop are close in form. Yellow crown on yellow stones is the weakest pair. Sign and cross still look a little laid on. The seal on the choir sheet has a made-up mark in it that looks like a letter when enlarged.

**Old, plain and polished (a pull request of its own, no money):** 17 things had 7 pictures, now each has its own. `into_app.py` makes them out of the same paintings, and of vial and horn:

| | How it looks |
|---|---|
| Old, 3 stars | The color has faded, rust or dirt in clouds, scratches. No light |
| Polished, 4 stars | Silver where the best is gold, a glint, a faint silver light. The storm is blue, the medicine rose |
| Best, 5 stars (mirror and hammer too) | Gold, in a golden light |

`docs/pictures/T-261/5-old-polished-best.jpg`: old, polished, best from top to bottom, at 240, 96 and 48.

| Judges and measure at 48 | What was done |
|---|---|
| Polished and best differ by the light alone, "seen alone I could not say" | Silver against gold |
| Vial and storm glass still a risk alone | What is in the glass has another color |
| Both spears have a steel head, the likeliest mix-up | The best has a golden head |
| Old and polished spear 6.8 apart, horn 11.0, the limit is 12 | The old head is rusty all over, and the polished ones got the faint silver light. Now the closest pair of the three is 12.2, polished and best spear |
| The gold light inside the strap of the horn: "looks like leftover background" | No light in a closed hole |
| The dull globe and vial look switched off, not old | Cracks in the glass; "pasted on" at first, now fainter where the glass is dark |

The last judge put all five groups into the right order. Seen **alone** at 48, rose and red vial are still the likeliest mix-up (35 %), then the spears and the old and best horn (20 %). Not judged again: the fainter cracks.

**Memory:** twenty more pictures took 3.10 of the 3.00 MB that the fight may (`CardTests`). The limit stays: the ones for the buttons are 408 instead of 448 wide, on a button of 224.

The app asks for the picture by the whole id (`Things.Plainly`, `FightWords.PictureOf`) and no longer strips "worn" and "polished". `Preview~/cards.mjs` no longer draws items: it would have written over the painted ones. A test reads the state out of the light around each picture, and finds old and polished swapped in the script.

Before and after, at 300, 96 and 48: `docs/pictures/T-261/4-before-and-after.jpg`. The start: `docs/pictures/T-261/1-now.jpg` (at 140, 96 and 48, horn and vial first), `2-guides.jpg` (by `art-src/items/guide.py`, free).
