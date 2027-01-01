# From the map to the fight

How a screen is made and tested: `Menu/README.md`. Places and times: `docs/REFERENCE_TOUR.md`. After the fight: `Results/README.md`.

| Page | File | Asks the server for |
|---|---|---|
| Map, chapter, list of a place | `MapPage`, `ChapterPage`, `StageListPage` | nothing: progress and energy are on the desk |
| Exploring, list of an event, of the giants, of the day | `ExploringPage`, `StageListPage` | `GetEvents` |
| Details of a stage | `StagePopUp` | `GetStageDrops` |
| Alone or together | `ModePage` | nothing |
| Prepare, not enough energy, a fight that is still open | `PreparePage`, `EnergyPopUp`, `OpenBattlePopUp` | `GetConfigVersion`, `GetGrowth` and `GetUnitEquipment` (how strong the team is), `RefillEnergy`, `GetOpenBattle`, `GiveUpBattle` |
| The fight | `QuestFight` | `StartBattle` |

- The config has stages and chapters, no places. `Stages.cs` deals the Normal stages of a chapter to five places in their order, each with its Hard ones. The names stand in `strings/text/quests.en.json`.
- `QuestFight` builds the fight from the answer and compares the fingerprint. Another one: it gives the fight back at once, with the energy.
- Before the energy sheet offers anything it asks for an open fight: giving that one up brings its energy back. It closes by itself when there is enough.
- An answer to Battle that finds the player on another page opens nothing there. Its fight stays open. When it says that an older one was closed, the page with Battle
  and the lists tell him as soon as he is back (`QuestFight.TellOfTheOld`). It is kept as long as the app runs, not on the phone.
- While the Battle scene loads `LeavingPopUp` takes every tap.
- `QuestFight.Now` is the open fight of this player. `Results/` sends its end with the `Token`. A fight that was left stays open, and the next Battle asks: go on or give up.
- Auto ticked: `QuestFight.Settings` says how each unit plays (`IAutoSettings`: set it once in a `Register`; `LoadAsync` runs when a page with Battle comes up, `Of(unit)` when a
  fight begins, null is "as a new unit"). Nobody sets it: no settings go along, and each unit fights as a new one does. Not ticked: all modes are Off for this fight.

## Who waits (T-246)

- `Foes.cs` reads from the config who is in a battle, how many, who the chief is (the boss of the last battle, or the one strong enemy there) and what hurts him: the table `elements.beats` that the fight uses.
- `Foes.Face` is the only place that knows a picture of an enemy. A boss is the painted giant, as in the fight. Everybody else has the sign of his element until the drawn enemies (T-241) are in:
  then a square picture in `Resources/Looks/Plain/Pictures` and one line there. The boxes of `StagePopUp` have the room, 84 for each and 176 for the chief.
- A row: normal is blue, Hard is red and says so, what was won is dark and only its number keeps the color. The number, the name, battles and energy lie on the kit's `stage-row` and take no tap.
- The strength on Prepare is a help and no gate. Without an answer it is not there, and Battle works. It is asked when a team has stood there for .3 s.

## Again and next, by themselves

"Keep going" on Prepare, after a win and on the sum opens `ByItselfPopUp`: this stage again or on to the next ones, 3, 5, 10 or no limit, and what that costs. Auto is always on then.

- `ByItselfRun` is one such run: team, stages, what came in, and why it ended. `ByItself` begins it, says after each win whether it goes on (`WhyStop`), and has the sentence. `Results/` begins the next fight.
- **Never a price that the player was not told**: a run that began in the free week ends a minute before the week does, one whose config changed ends too, and the sheet says a new price before Start takes it.
- The server knows nothing of it. Each fight is begun and ended like any other, with one request id of its own.
- The token ties a run to its fight. So another fight, or the same one after "Go on", never goes on by itself.
- `ByItselfKeeper` keeps it in the folder of the results. **After a start of the app it is over**: nobody expects fights, and energy that is spent, from an app that he has just opened. What came in is still told.
- Scenes are never shown in between, because no list and no Prepare comes up. They can be read later.
- Not in the first session (`ByItself.IsOffered`): there each page has one thing to do.
- "Next" is the next stage of the same chapter, a Hard one after a Hard one. A stage of the day, a giant and an event have none.

## Places of others

Prepare and the lists look for them in `MenuPlaces`. Without one there is no button.

| Id | Gets | From |
|---|---|---|
| `Units` | number of the team | T-079 |
| `Columns` | number of the team | T-079 |
| `Room` | id of the stage | T-082. Without it nobody is asked "alone or together" |
| `Shop` | id of the shop of an event | the shop |

## Beside the recording

The recording is not in the repo, and neither is a frame of it. Seconds are those of the full tour. The preview is made without Unity:
run the tests (`--filter FullyQualifiedName~Quests`), then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder outside the repo]`.

| Capture | Second | The same | Not the same, and why |
|---|---|---|---|
| `Quests-list`, `-list-hard` | 104, 131, 277 | title plate with the name of the place, rows with flag, number, name, goals, stars, words, battles and energy on the right, magnifier, Hard in red and first, Back | no helps, hints or story: we have none. Alone stands where the number of players does |
| `Quests-details` | none | - | the recording does not open it. Drops with their chances (law 6), goals with their rewards, names and number of the enemies, what the last one is weak to |
| `Quests-chapter`, `-chapter1` | 106 | name on a pill, wide banners with flag and a dark line with the name, own bar at the foot | a cut of the painting of the chapter for each place, its name in the color of the element (T-216). Closed ones are dark and say so on a flag |
| `Quests-map`, `-map-large` | 110 | no top bar, lands with an emblem, chapter, name and flag, clouds over what is closed, plus and minus on the left | islands and clouds are painted (T-136), one for each of the chapters 1 to 3, their empty place under the emblem. The sea of clouds stands still. The map moves up and down, and when it is large a swipe lets it glide aside in .3 s. It does not follow the finger sideways: the kit tells of a swipe only when the finger is gone. World stays on the bar |
| `Quests-exploring`, `-event` | 120 to 131 | tabs, banners with days left, list of an event with exchange and what was earned | tabs are ours: events, giants, material, training. No tower and no co-op list: we have none. The fifth button is Exploring, there it is the calendar |
| `Quests-mode` | 133 to 135, 143 | two tall cards beside each other, energy below, a wide banner with help | two ways, not three: who strangers are is asked in the room |
| `Quests-energy` | 139 | dark sheet, two lines, rows with what is held and Use, Cancel, afterwards the same page | only the refill: we have no energy items. It costs crystals, so it asks first |
| `Quests-prepare` | 146 to 150 | plate with stars, magnifier, four cards, arrows and dots, round Equipment, band with the cost, Back, Battle, Auto | no food, no items: in the band stand who waits, what hurts him, the level and the strength of the team. "Keep going" stands beside Equipment. "Teams" leads to T-079 |
| `Quests-keep`, `Quests-keep-next` | none | - | ours: many fights by themselves. No picture from Unity: their time is used up (`NoPictureIsLeftOut`). Its button stands on Prepare, at the right of Equipment |
| `Quests-open` | none | - | ours: the server keeps a fight that was not finished |

`ScreenshotTests.Places` holds the places on three kinds of glass without Unity. Eight pictures (`stages`, `stage-details`, `chapter`,
`map`, `exploring`, `alone-or-together`, `prepare`, `prepare-energy`) come from Unity after each merge.

## Pictures (T-216)

`Menu/Logic/BannerArt.cs` is the closed list: which picture a place, an event, a giant, a daily stage or a mission has comes from its kind and id, and an id
nobody knows gets the picture of its kind and plain words ("An event"), never the id. `Apart` keeps two alike from standing below each other. A new event: one word of its
id in `Events` there and a picture of 1200 x 400 in `Art/Banners` (`Paint~/banners.py`). What it is about stands right of the middle, the left is dark for the name.
The banner itself is `banner-card` with form `place`: `role` colors the name and sets the sign of the element before it, `text3` is one line of what is there, `icon` is a hero cut out for the right end.

## What the server does not say yet

- Whether a stage of the day, of an event or a giant was won, and its goals. So those rows have no flag and no goals.
- Which giants there are. The list is every boss stage of the config that is in no other list.
