# The third build, 1 January 2027

Build `b0ff3a15` (robot run 53194530616), a fresh install, 1080x2400, a mouse-like hand, nothing skipped: read by the script to Home, then played by hand to the result of 1-5.
**13 min 4 s of the game, green:** no dead end, no fault in the log, sound and picture 7 ms apart at most, no black moment of 0.3 s or more outside the change between two battles.
Films: [1, to Home](third-build-1-to-home.mp4), [2, from Home](third-build-2-from-home.mp4). **Times are of the whole play. For film 2 take away 403 s.** Taps: [taps-third-build.txt](taps-third-build.txt).
Compared with [the second build](../second-build/README.md).

## The first touch of a fight (PR 399): gone

The card was tapped away and the first hero touched at once: a tap in the very next order (232.2), a short flick of 74 units (291.5), and a tap 33 ms later (343.7). **All three were taken:** the ring shows at the finger while the card still fades.
Both taps called the skill, which came when the fight began. For the flick only the ring and the jump of the card can be seen, because no Arts is ready in the first second of a fight. On the second build three of three such taps were lost.

## Gone

| Old finding | Now |
|---|---|
| The dead bar on the equipment page | "Shop" leads to the shop (432) |
| A slot without a sign | It has a green plus |
| The shop begins with what nobody can pay | "Camp Store" comes first: Smith's Powder for gold, and it says what it is for. Bond Stone is explained too ([05](05-shop-has-something.jpg)) |
| "What came" is a small card on an empty glass | The hero stands large on the platform, with stars and name ([06](06-what-came-is-a-stage.jpg)). Seen for one summon, not for eleven |
| The stretched portal, "5 stars for sure by summon 1" | Round, and "Every summon brings 5 stars" |
| "Exploring" opens on an empty tab | It opens on "Material", with two stages |
| The team is chosen after the story; the enemy has no picture | First the team, with the enemy large beside it ([09](09-enemy-has-a-picture.jpg)), then the story, then the fight |
| Rank up is one small line | A moment of its own, and it says what one gets ([08](08-rank-up.jpg)) |
| The hole in the menu | Gone, and a small arrow says that more lies below |
| The black bar "I feel it already!" | A small framed note at the top. The empty floor of "Enhance" is gone too |
| "Training Notes x23" and nothing else | "Gives a hero XP. One of the same element learns more from it." |
| "Smith's Powder" is a white wheel; "Worn" meant two things | A bag, and the items are called "Old ..." |

## Better

| Old finding | Now |
|---|---|
| The heap at the right edge | The fights begin in the middle with room between all. Later they still drift into the right third ([04](04-heap-still.jpg)) |

## Still there, the worst first

| Time | | Picture |
|---|---|---|
| 599.7 | **The grey box with hard edges** at the last blow of 1-4, half a second. In 1-5 it did not come | [01](01-grey-box-still.jpg) |
| 532 to 600, 690 to 756 | **The strong sheet of color during Arts:** green, violet, red. By the same measure it lies over about two thirds of 1-4 and 1-5, before it was about half. Other heroes, so it is not the same fight | [03](03-strong-colour-still.jpg) |
| 44 | "Nothing works on this unit now" over the lesson (expected, PR 402 is not in) | |
| 509 to 526 | Dorrin's shield hides Kaeda up to the chin | |
| 175 to 218 | The portal: about 40 s for eleven heroes with the same gold rings | |
| 426 | Scythe and staff stand over the title of the equipment page | |

## New

| Time | | Picture |
|---|---|---|
| 232.3, 291.5, 343.7 | **The card before the fight flashes back.** It fades in 0.2 s, and right after that the whole dark card stands there again for one single picture. In each of the three fights that I measured here, and in three of three of the second build, where I had overlooked it. A flicker at the beginning of every fight | [02](02-card-flashes-back.jpg), 13 pictures in a row |
| 474 | One hero: the boxes lie over his feet, and the ground under him is cut at the edge of the glass | [07](07-feet-behind-the-boxes.jpg) |
| 765 | 1-5: "Gold earned 2,500", and on the next page Gold "x1,000" | |

**A hint for the flash, not proven:** the card goes by `KitScreen.Close` (`BattleScreen.cs:165`), and `LiveScreen.Over` lets a screen stand "for one more picture" after it is gone. That is just the picture in which it comes back. Another page of the kit that fades may do the same. I did not look for one.

## Not looked at

"Now open for you" after 1-5 (I ended one page before it), "Last battle" over a cut-in (it did not fall together this time), half numbers under cut-ins, 900x1600, the tablet.

## Would a player call it finished?

**Changed to yes:** What came, Exploring, before the battle. **From no to nearly:** shop, menu, equipment. **Still nearly:** the fight, and it is the last large piece: the box, the sheet of color and the flash.
