# The sixth build, 2 January 2027

Build `2f5b793d` (robot run 53279659976), a fresh install, 1080x2400. To Home in 6 min 7 s, nowhere stuck. Times are of the whole play. No fault in the app's log in 18 min 47 s.

- [Film with sound from the first tap to Home](film-from-the-first-tap-to-home.mp4), and [the walk as a list](walk.md): page, what was tapped, what came, how long until the next tap. A robot reads here, so the times are its own (6.4 s for most pages), not those of a hurried player.
- Fights with sound: [1-4 at 1x, Auto off](fight-1-4-rows-of-arts-at-1x.mp4), [1-5 at 2x, Auto on](fight-1-5-rows-of-arts-at-2x.mp4), [1-6 at 2x, Auto off](fight-1-6-rows-of-arts-at-2x-auto-off.mp4).
- [All taps](taps.txt), [the robot's report](report.txt). **The report says RED through my fault, not the app's:** one of my waiting times was also my special order for a fight, and the robot waited four minutes for one.


## The first fight: three short moments

[Pictures 0.1 s apart](01-first-fight-three-moments.jpg), [each single picture](02-the-same-each-picture.jpg), [film of the whole fight](first-fight.mp4).

| Time | What it is | How long | Who is missing |
|---|---|---|---|
| 32.87 | **A pale grey flash** over the field, in the moment in which the card with the giant goes. Not an empty field | 1 picture, 0.03 s | nobody |
| 45.43 | **Empty field** after the first cut-in, Ember March of the lesson | 1 picture, 0.03 s | heroes and giant; place, bars and signs stay. In the next picture all are there, whole |
| 79.3 | The fight is won and it gets dark | | nobody, a false alarm of my search |

**All other cut-ins of this fight end well** (57.9 to 71.4, looked at picture by picture): the fighters stand there at once. In the build before, each one had two empty pictures and two with ghosts.
The one that fails is the one that goes by itself: first the hero fades, then the red panel stands there alone for a picture, then nothing.
**The pale flash comes in all four fights of the walk** (32.87, 208.27, 263.90, 313.47; [the one of 1-1](03-pale-picture.jpg)), once each, just as the card begins to go. Later too in 1-5 (515.70) and 1-6 (1009.60); a search through the whole film finds these six and no other, so 1-4 had none. The fourth build had it too; I had looked only at the cards below then. The old fault, the whole dark card that stood there once more, is gone.

## Fights by hand: four Arts swiped one after the other, again and again

1-4 at 1x with Auto off: 22 rows of four swipes, won in 1:20. 1-5 at 2x with Auto on: 10 rows, won in 0:52. 1-6 at 2x with Auto off: 13 rows, won in 1:53.

**Worst first**

1. **At 2x with Auto on the name comes long before the painting.** In 10 of 16 cut-ins of 1-5 the band with the name stands at the feet for 5 to 14 pictures (0.17 to 0.47 s) while all stand in the field. Then the painting comes for 9 pictures (0.3 s) and the same name jumps up with it. One reads the name twice and thinks the painting is late. [Soft Dawn at 533.8 s, each 0.1 s](04-name-long-before-the-painting.jpg). Times: 524.10, 530.20, 533.83, 535.90, 540.20, 544.20, 545.50, 549.90, 551.40, 560.53. With Auto off it is rare: once in 1-4 at 1x (485.53, 14 pictures) and once in 1-6 at 2x (1081.00, 6 pictures). So it meets whoever lets Auto play fast. It is the wait for light in `ImpactShow.Run` (`LongestWaitMs`, 600 ms), which is meant so: the guard against flashes has no room yet. Its remark says that three in a hundred find no room; how often one waits it does not say. A way out without touching the guard: show the band only together with the painting, and alone only when none comes.
2. **One empty picture after a cut-in that ends by itself**: 420.5, 443.1 and 468.27 at 1x, the same as 45.43 in the first fight. The hero fades, the panel stands alone for a picture, then a picture without anybody. [Two of them, each picture](05-one-empty-picture-after-a-cut-in.jpg). At 2x there was none in two fights. In the build before it was after every cut-in, with four pictures.

**Good**

- No picture in which one of the fighters is missing for longer, apart from the single pictures above.
- I saw no cut-in play twice and no figure drawn twice. I looked at every picture of two rows at 2x, and at 2 to 5 pictures a second of the rest, so a fault of one picture could have escaped me there.
- The first-win gift of 1-5 (1,500 gold, 3 powder) is on the page now, and the purse agrees: 4,100 + 2,500 = 6,600.

**No swipe was lost.** Measured from the film: who had the sign "Arts" lit when the finger swiped, and when it went out.

| Fight | Swipes with the sign lit | Taken | The sign goes out after |
|---|---|---|---|
| 1-4, 1x, Auto off | 18 | 18 | 0.5 to 2.6 s, once 3.9 s: his painting came at once, and he waited behind Halden |
| 1-6, 2x, Auto off | 20 | 20 | 0.4 to 1.6 s |
| 1-5, 2x, Auto on | 0 of 40 | | says nothing: Auto fired each Arts before the finger came |

**Two fingers at once work:** two joint presses on two hero cards (1018.27 and 1020.10), and all four skills fired.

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

## Other pages a new player meets

[Home, Missions, Starter, Join a room, Arena](11-missions-rooms-arena.jpg). With the test gifts the account was at rank 20, so all was open.

- Good: "Missions" and "Starter" have headings of their own now and no longer look like one list. Empty pages say what one can do. Missions, results and drops are easy to read.
- Good: with better items in the bag "Continue" says "First put on better items" and opens the equipment. After one visit it goes on with the story.
- Small: in the empty gifts it still says "0 waiting". In the Arena it says "Without a team you cannot fight", and yet the gold button is "New list" and not the team.

## Not done

Lost taps on Home: my row of 20 taps on "Continue" is worth nothing, because the card "Now open for you" lay over it for 17 of them, and one met another page. The two that reached Home worked, and one more after them. To be done again in the next build, which has 448.
