# The sixth build, 2 January 2027: first findings, half finished

Build `2f5b793d` (robot run 53279659976), a fresh install, 1080x2400. To Home in 6 min 7 s, nowhere stuck. Times are of the whole play.

## The first fight: three short moments

[Pictures 0.1 s apart](01-first-fight-three-moments.jpg), [each single picture](02-the-same-each-picture.jpg), [film of the whole fight](first-fight.mp4).

| Time | What it is | How long | Who is missing |
|---|---|---|---|
| 32.87 | **A pale grey flash** over the field, in the moment in which the card with the giant goes. Not an empty field | 1 picture, 0.03 s | nobody |
| 45.43 | **Empty field** after the first cut-in, Ember March of the lesson | 1 picture, 0.03 s | heroes and giant; place, bars and signs stay. In the next picture all are there, whole |
| 79.3 | The fight is won and it gets dark | | nobody, a false alarm of my search |

**All other cut-ins of this fight end well** (57.9 to 71.4, looked at picture by picture): the fighters stand there at once. In the build before, each one had two empty pictures and two with ghosts.
The one that fails is the one that goes by itself: first the hero fades, then the red panel stands there alone for a picture, then nothing.
**The pale flash comes in all four fights of the walk** (32.87, 208.27, 263.90, 313.47; [the one of 1-1](03-pale-picture.jpg)), once each, just as the card begins to go. The fourth build had it too; I had looked only at the cards below then. The old fault, the whole dark card that stood there once more, is gone.

## Fights by hand: four Arts swiped one after the other, again and again

1-4 at 1x with Auto off: 22 rows of four swipes, won in 1:20. 1-5 at 2x with Auto on: 10 rows, won in 0:52 ([film](fight-1-5-rows-of-arts-at-2x.mp4)).

**Worst first**

1. **At 2x the name comes long before the painting.** In 10 of 16 cut-ins the band with the name stands at the feet for 5 to 14 pictures (0.17 to 0.47 s) while all stand in the field. Then the painting comes for 9 pictures (0.3 s) and the same name jumps up with it. One reads the name twice and thinks the painting is late. [Soft Dawn at 533.8 s, each 0.1 s](04-name-long-before-the-painting.jpg). Times: 524.10, 530.20, 533.83, 535.90, 540.20, 544.20, 545.50, 549.90, 551.40, 560.53. At 1x clearly once (485.53, 14 pictures). It is the wait for light in `ImpactShow.Run` (`LongestWaitMs`, 600 ms), which is meant so: the guard against flashes has no room yet. Its remark says that three in a hundred find no room; how often one waits it does not say. A way out without touching the guard: show the band only together with the painting, and alone only when none comes.
2. **One empty picture after a cut-in that ends by itself**: 420.5, 443.1 and 468.27 at 1x, the same as 45.43 in the first fight. The hero fades, the panel stands alone for a picture, then a picture without anybody. [Two of them, each picture](05-one-empty-picture-after-a-cut-in.jpg). At 2x my search found none. In the build before it was after every cut-in, with four pictures.

**Good**

- No picture in which one of the fighters is missing for longer, apart from the single pictures above.
- I saw no cut-in play twice and no figure drawn twice. I looked at every picture of two rows at 2x, and at 2 to 5 pictures a second of the rest, so a fault of one picture could have escaped me there.
- The first-win gift of 1-5 (1,500 gold, 3 powder) is on the page now, and the purse agrees: 4,100 + 2,500 = 6,600.

**Not measured:** whether each single swipe was taken. A swipe on a hero who is not ready does nothing by design, and the list of taps does not say who was ready.

## One Arts, a picture each 0.1 s

[Halden, Long Shadow](06-halden-arts-each-tenth.jpg) from 419.7 s and [Pell, Tangled Up](07-pell-arts-each-tenth.jpg) from 467.4 s, both at 1x, 5 s each.
In both about 1.1 s go by between the end of the painting and his first blow, and for the first 0.2 to 0.3 s of that everybody stands still.

## Weapons and the forge

With test gifts (5,000 crystals, not bought) I summoned eleven times in The Open Armory.

**Worst first**

1. **The Armory shows a sword and calls it Breach Spear.** Large picture, 5 stars, ATK 75, but a sword ([left](08-weapons-wrong-picture-and-signs.jpg)). The painted spear is in the app and nobody sees it where it is sold. `BannerView.cs:386` takes the general sign (`"icon_" + Things.Icon(about)`) instead of `Things.OwnPicture`, which `RevealPopUp.cs:384` uses. **Repaired in the code of `ac33bdc7` (T-283)**, not seen in a play yet.
2. **On "What came" all eleven carry the sign of a sword**, also vials, glasses and seals ([middle](08-weapons-wrong-picture-and-signs.jpg)). In the item list the same pieces have the right signs and colors: staff, shield, cross, horn ([right](08-weapons-wrong-picture-and-signs.jpg)). `RevealPopUp.cs:350`, `Things.Icon(card.Id)` knows no type. **Repaired in the code of `ac33bdc7` (T-283)**, not seen in a play yet.
3. Small: "New" stands on the last of several equal pieces there, so the first two Old Mending Vials look known and the third one new. Still so in `ac33bdc7`.
4. Small: on the tall phone the spear on the enhance page stands at the right edge, and the middle is empty ([picture](10-spear-at-the-edge.jpg)). Under the item list and the forge half of the page is sky.

**Good:** old, polished and best are told apart at once: dull with brown feathers, steel with red feathers, gold with a glow. The best piece comes last, large and in gold light. Enhancing from level 1 to 2: a ring of light, "ENHANCED", ATK counted up from 24 to 27, 500 gold taken, next step ready about 1.5 s later.

**The forge** opens before anything can be made in it: all five say "After chapter 1 of the story", and the page of each one says so again over a dull button ([picture](09-forge-after-chapter-1.jpg)). Clear, but the brightly lit house in town promises more. Behind it lies a bright sky and not a smithy.
