# Units: team, list, one unit, growing

How a screen is made and tested: `Menu/README.md`. Places and times: `docs/REFERENCE_TOUR.md`. The equipment: `Equip/README.md`.

- **The server decides.** A page sends its request to the preview, shows the answer, and sends the mark of that preview with the step. No price, cap or
  rule is here. A code of the server becomes words in `strings/text`: `units.short.[code]` on a button, `refused.[code]` in a sentence.
- **GrowPage** is every page on which something grows, also for items. A page of its own says only what it is about: its `GrowSheet`, what is `Missing`,
  what the main button does. The show after a step is there too, with its times at the top. A tap ends it, nobody waits for it; one on the main button does nothing else.
- **No answer is not a no.** When nobody can say whether a step was paid, or a refusal brings nothing, the page forgets how the thing was, asks anew, and what was chosen is chosen again by the player.
- **GridPage** is every list of cards with filters. It keeps about sixty cards for a thousand things (`LongList`).
- **MaterialPage** chooses what is used up. What is locked, worn or in a team is dull and says why. Nothing happens before the main button of the page behind it.
- **One number for a Limit Break with several copies:** `BreakPage.AtOnce` is 1, as long as the server takes one in a call (T-087 brings five).
- **A keyboard** is Unity's, so `Typing.Start` is set from outside (`Keys.cs`); a test sets its own.

## Beside the recording

The recording is not in the repo, and neither is a frame of it. Seconds are those of the full tour. The preview is made without Unity:
run the tests (`--filter "FullyQualifiedName~Units|FullyQualifiedName~Equip"`), then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder outside the repo]`.
`UnitPreviewTests.Table` and `EquipPreviewTests.Table` hold places that were measured.

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Units-team` | 313 | four figures 271 apart, leader, level and Luck, arrows, dots, shield, Auto, Save and Load, four large buttons with a line, small one at the left | no support unit, crests or selling of units: not at launch, their places stay free. A team has a number and no name. The word on the shield is short, so that it is not cut. No platforms: plain look |
| `Units-teams` | - | the button that opens it | the recording never opens it: one row a team with faces, Save and Load, and it asks when something would be replaced. Auto team asks too |
| `Units-list`, `Units-filter` | 368, 369 to 372 | five a row, count beside the title, panel with rarity, element, Close, search and favourites, works at once, elements with their sign, search field, list below the panel | two buttons beside the title: labels are not at launch. Rows of the panel stand further apart, so that a finger hits them |
| `Units-order` | - | - | never opened there: our four orders |
| `Unit` | picture of a unit page | plate with stars, values left, figure over the whole screen, arrows, passives, equipment, Arts and Skill at the foot | one Arts at a time, an arrow turns to the next. Bonus of the equipment in a second color |
| `Unit-enhance` | list 322, page as 338 | the page of Limit Break: name and star, two lines, values old and new, three plates, figure right, bar, five places, gold, Back and main button | the recording opens only the list. Use what I have is ours. Boosts stand where the limits for equipment stand at Limit Break |
| `Unit-material` | 335 to 337 | grid of five, Selected across what is chosen, the others go dull when nothing more fits, how much is held in the title line, Set beside Back and it counts along | the count of all units is not in the title line.  one kind of ours can be taken many times, so a bar has minus, plus, ten and all |
| `Unit-light`, `Unit-word`, `Unit-says` | 354 to 362 | sheet while it waits, light from the places in 1 s, flash, the word over the values, then the sentence: the values are at their end with an orange MAX, only the bar runs, and at each step LEVEL UP comes letter by letter over it (its middle 1020 of 1871 there, 1389 on our 2340) | the word comes at once and not in waves of color, it does not sparkle, and the letters do not fall into their place. A tap ends it, and the main button does not hear for half a second after that |
| `Unit-evolve` | list 325 | only what can evolve is in the list | the recording never opens the page. Needed material with have and need, what the unit becomes, other ways to pay behind a button |
| `Unit-break` | 333 to 362 | breaks, limits for equipment old and new, bar with steps, five places, MAX, dull button while nothing is chosen | one place opens, the server takes one copy or stone in a call. It asks before a unit is gone |
| `Equip-columns` | 317 to 319 | four columns 267 apart in the order of the fight, values with the bonus, three items, Auto equip, Finish, Reset, dark tabs, one page fades into the other | no Save and Load for each column: the server keeps no sets, the place is free. The star is the breaks, as on every card of ours |
| `Item-one` | picture of an item page | stars and type beside the title, picture in the middle, breaks, level and values left, ability, Back and favourite | no second ability and no compendium: we have none |
| `Equip`, `Equip-wear`, `Equip-list`, `Item-enhance`, `Item-break`, `Sell` | - | built as their neighbours of the units | the recording never opens them |

## Pictures of the heroes

`Things.Face`, `Head`, `Bust` and `Figure` (`Menu`) name them, they lie here in `Resources/Looks/Plain/Pictures`. `art-src/units/portraits.py` cuts them out of the approved painting of each hero at the point that his `figure.json` marks (R77): in the
first three the eyes of all lie at one height and are equally large. A new hero: his eyes into that script, run it, his id into `Things.WithPictures`. `UnitPicturesTests.EveryHeroHasAFace` says who is missing, and that no two are the same.
