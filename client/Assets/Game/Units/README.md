# Units: team, list, one unit, growing

How a screen is made and tested: `Menu/README.md`. Places and times: `docs/REFERENCE_TOUR.md`. The equipment: `Equip/README.md`.

- **The server decides.** A page sends its request to the preview, shows the answer, and sends the mark of that preview with the step. No price, cap or
  rule is here. A code of the server becomes words in `strings/text`: `units.short.[code]` on a button, `refused.[code]` in a sentence.
- **GrowPage** is every page on which something grows, also for items. A page of its own says only what it is about: its `GrowSheet`, what is `Missing`,
  what the main button does. The show after a step is there too, with its times at the top. A tap ends it, nobody waits for it; one on the main button does nothing else.
- **No answer is not a no.** When nobody can say whether a step was paid, or a refusal brings nothing, the page forgets how the thing was, asks anew, and what was chosen is chosen again by the player.
- **GridPage** is every list of cards with filters. It keeps about sixty cards for a thousand things (`LongList`).
- **MaterialPage** chooses what is used up. What is locked, worn or in a team is dull and says why. Nothing happens before the main button of the page behind it.
- **Several breaks at once:** `GrowthInfo.MostAtOnce` says how many go in. All of them or none. "Use what I have" takes stones, then copies that never grew; one that has levels or breaks is only ever taken alone, and one that is awakened or was boosted never: he chooses it himself.
- **How many stars a place takes later** (`SlotStars`) is the one rule of the server that is here a second time; `SlotStarsTests` in `client/Dotnet/ServerTests` holds the two together. A place that takes fewer stars than any item has is locked, and says what opens it.
- **Where a material comes from** (`Sources`) is read out of the config: daily stages, giants, story, raid, the shops that are always there. A new stage or shop needs no word here. Awakening opens on the way that can be paid, else on the one that can be earned.
- **A keyboard** is Unity's, so `Typing.Start` is set from outside (`Keys.cs`); a test sets its own.

- **The team on its strip** (`TeamStrip`, T-218): one picture from side to side in the color of the leader, deep red when he is ascended, the sign of his element in it, and the pixel figures of the fight on lit platforms (`unit-card`, form `stand`). The buttons lie on one
  plate, `console`; its place for Crests stays free. `pictures.json` has the name, size and safe area of every one of these files: one of the same name and size takes the place of ours without a change in code. Ours are stand-ins (R112) made by `Preview~/team.mjs`:
  do not run it over the files of an artist. The strip breathes (`TeamLife`, T-245): a page with it has one `TeamLife`, calls it in `Tick` and shows `TeamStrip.Living`. A new hero needs `stand_<id>`, `stand_<id>_1` and `_2` (half and wholly breathed out, `Preview~/idle.py` cuts them from the fight; run it after `team.mjs`, which writes the list anew) and a line in `Resources/Units/figures.txt` that says how far he reaches to the left and right; where he grows, the same file stands half as large again. All but these figures are packed on phones (`LookPictures`), and `TheyArePackedForPhones` holds the limit.
- **Growing** stands on the same wall and floor (`TeamStrip.Stage`), the values on a quiet plate. After a step (`GrowPage.Lights`) a fire runs over the places one after another, each sends a ribbon, the figure glows once, and the word comes letter by letter. Everything gets brighter once at most (R85, `TheFireRunsOverThePlaces`). Before the tap only the arrows to the new values beat, and not for a player who wants less movement.

## Beside the recording

The recording is not in the repo, and neither is a frame of it. Seconds are those of the full tour. The preview is made without Unity:
run the tests (`--filter "FullyQualifiedName~Units|FullyQualifiedName~Equip"`), then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder outside the repo]`.
`UnitPreviewTests.Table` and `EquipPreviewTests.Table` hold places that were measured.

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Units-team` | 313 | four figures 271 apart, leader, level and Luck, arrows, dots, shield, Auto, Save and Load, four large buttons with a line, small one at the left | no support unit and no selling of units, a free place for Crests. Selling is that of items. A team has a number and no name. The word on the shield is short, so that it is not cut. The strip in the color of the leader and one plate for all buttons are ours. The teams are named beside the title, because tall weapons reach to the top of the strip |
| `Units-teams` | - | the button that opens it | the recording never opens it: one row a team with faces, Save and Load, and it asks when something would be replaced. Auto team asks too |
| `Units-list`, `Units-filter` | 368, 369 to 372 | five a row, count beside the title, panel with rarity, element, Close, search and favourites, works at once, elements with their sign, search field, list below the panel | two buttons beside the title: labels are not at launch. Rows of the panel stand further apart, so that a finger hits them |
| `Units-order` | - | - | never opened there: our four orders |
| `Unit` | picture of a unit page | plate with stars, values left, figure over the whole screen, arrows, passives, equipment, Arts and Skill at the foot | one Arts at a time, an arrow turns to the next. Bonus of the equipment in a second color. The figure stands right of the values in the shape of its painting, on the lit stone of Home |
| `Unit-enhance` | list 322, page as 338 | the page of Limit Break: name and star, two lines, values old and new, three plates, figure right, bar, five places, gold, Back and main button | the recording opens only the list. Use what I have is ours. Boosts stand where the limits for equipment stand at Limit Break |
| `Unit-material` | 335 to 337 | grid of five, Selected across what is chosen, the others go dull when nothing more fits, how much is held in the title line, Set beside Back and it counts along | the count of all units is not in the title line.  one kind of ours can be taken many times, so a bar has minus, plus, ten and all |
| `Unit-light`, `Unit-word`, `Unit-says` | 354 to 362 | sheet while it waits, light from the places in 1 s, flash, the word at the feet of the figure beside the values, then the sentence: the values are at their end with an orange MAX, only the bar runs, and at each step LEVEL UP comes letter by letter at the feet of the figure. There it stands over the bar in the middle of the page (1020 of 1871); ours crossed the values on a small phone and a tablet, so bar and words stand beside and under them | the word comes letter by letter, but not in waves of color, it does not sparkle, and the letters do not fall into their place. A tap ends it, and the main button does not hear for half a second after that |
| `Unit-evolve` | list 325 | only what can evolve is in the list | the recording never opens the page. Needed material with have and need, what the unit becomes, other ways to pay behind a button |
| `Unit-break` | 333 to 362 | breaks, limits for equipment old and new, bar with steps, five places, MAX, dull button while nothing is chosen | one place, and a line that says so: the server takes one copy or stone in a call so far. It asks before a unit is gone |
| `Equip-columns` | 317 to 319 | four columns 267 apart in the order of the fight, values with the bonus, three items, Auto equip, Finish, Reset, dark tabs, one page fades into the other | no Save and Load for each column: the server keeps no sets, the place is free. The star is the breaks, as on every card of ours |
| `Item-one` | picture of an item page | stars and type beside the title, picture in the middle, breaks, level and values left, ability, Back and favourite | no second ability and no compendium: we have none |
| `Equip`, `Equip-wear`, `Equip-list`, `Item-enhance`, `Item-break`, `Sell` | - | built as their neighbours of the units | the recording never opens them |
