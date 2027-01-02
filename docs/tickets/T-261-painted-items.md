## T-261 Items are painted

**User:** What I win looks like a thing I want to own, and not like a sign for it

**Lane:** serial

**Read:** This file, rulings R115, R116, R120, `art-src/units/menu/still/signs_3/level-0-1/asset.json` (the sheet horn and vial come from), `client/Assets/Art/UiKit/Paint~/things.py`, `tools/art/jobs/README.md`

**Borrows:** The painted sheets of the kit and the code that cuts them (`Paint~/look.py`), our own signs as guide. Nothing is fetched

**Owns:** `art-src/items/`, `art-src/units/items/`, a part "items" of `tools/art/jobs/north_star.json` with its code and test, the pictures of the things listed below in `client/Assets/Art/UiKit/Resources/Looks/Plain/Pictures/` and `client/Assets/Game/BattleOverlay/Resources/Looks/Plain/Pictures/`, `Paint~/things.py`, `client/Assets/Game/Menu/Tests/Logic/ThingsTests.cs`, `docs/pictures/T-261/`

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

**Proposed limit: 1 dollar for everything.** Three tries for each of two sheets with Flux (.36), one sheet with Sunburst if Flux does not hit the hand (.35), nine single things at .03 for what fails alone (.27): .98.

**First try:** sheet 1 and nothing else, with the guide and `signs_3` going along. Then cut, laid beside horn and vial, and judged blind. Only then sheet 2.

**Words of sheet 1** (draft; fixed by fingerprint when the tool opens):

> A sheet of twelve separate painted things for a fantasy role playing game, in three rows of four. The first picture is the plan: keep each thing, its place, its size and its direction, and paint it anew. The second picture is the measure for the hand: the same brush, the same dark contour, the same deep shadows and glossy light from above left, real material that one could touch. First row: a spear with a broad steel head, leather and two red feathers at a worn wooden shaft; a ball of thick glass on a brass foot with a violet storm and one bolt inside; a leather pouch tied with a gold cord, gold dust spilling from its seam; a broken piece of gray rock from a giant, with sharp edges and fine cracks. Second row: a square gold seal standing on its corner, a steel shield in its middle, two red silk bands below; a gold hand mirror with a red stone, its silver glass cracked; a heavy steel hammer with two gold bands and a wrapped wooden grip; three stacked bars of dark steel. Third row: a plump gray seed with one small leaf; a plain gray whetstone; a thick coil of light hemp rope; one cut gray crystal. None touches another. No letters, no numbers, no text, no boxes, no people. The background and every opening are one perfectly flat pure bright green, without shadow, gradient or reflection.

**Tests to come:** ground left and holes as in `test_bought_showcases.py`; each pair at 48; each thing one file; the tool with its refusals as for R121.

Pictures: `docs/pictures/T-261/1-now.jpg` (at 140, 96 and 48, horn and vial first), `2-guides.jpg` (by `art-src/items/guide.py`, free).
