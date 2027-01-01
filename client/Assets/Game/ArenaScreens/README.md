# ArenaScreens: the Arena

`ArenaPlaces.Arena()` is the place `Arena` of Home and of the town. It needs the unlock `Arena` and goes with the switch `Arena`. The server decides everything of value (`server/Game.Server/Arena/README.md`); the pages ask and show.

| Page | What | Server |
|---|---|---|
| `ArenaPage` | class and way to the next one, season, tries, defense team, the opponents, medals and their shop | `OpenArena`, `SetDefense`, `FindOpponents` |
| `ArenaTeamPage` | the team of the opponent, the own one, Auto, Fight | `GetConfigVersion`, `StartArena` |
| `EntrancePopUp` | both teams come in and stand for 1.5 s, a tap skips it. Meanwhile the fight is put together | nothing |
| `OpenFightPopUp` | a fight that was begun and never ended: go on, or give up | `GetArenaFight`, `GiveUpArena` |
| `ArenaEndPage` | how it ended, medals, badge or rating | `FinishArena` |
| `ArenaRankingPage` | the Masters of this season or the last one: three on metal, the rest below, the own place at the foot | `GetArenaRanking` |
| `ArenaNearPopUp` | the player between the five above and the five below | nothing: the last answer |
| `ArenaRewardsPopUp` | a win, the next ranks, the season, the last season | nothing: `config/arena.json` and the last answer |

## The ranking

- **Pages** (`RankingList`). Each page of 50 is of another moment, and others fight meanwhile. So with the next page the one before it is asked for again. The same people on it: nobody has crossed its end. Others: the one before that too, up to one where nothing changed. So nobody stands there twice and nobody is left out. A page that comes costs two calls, one more for each page that somebody crossed. **At most 40 for one list** (`RankingList.MostCalls`), however restless it is: twenty pages twice. A list that is read anew asks for all its pages once, then for the older one of any two pages that show the same person, until the list fits together (whoever goes from one page to another moves everybody between by one). Who stood at an end of a page and is nowhere when that page comes again has gone over the end, so the page there is asked for again too: that happens when one player leaps far in one step (`NobodyIsLostWhenOneLeaps`). The questions that are left go to a second look, the oldest page first. Who stands there twice when the 40 are used up is shown at the upper place, and the next page asks again. **Known gap:** when the one who moves is not shown and falls out of the list, no answer says so. From 18 pages on the second look does not reach every page, and then one line can be missing until the next answer (`NobodyIsLostFarDown`: 4 of 200 lists).
- **Without `After`.** The server can also go on exactly behind the last line of a page. Then no neighbour is lost, but whoever climbs over that line while one scrolls would be missing and whoever falls below it would stand there twice, so the page before would have to be asked for all the same. The numbers of the lines are simpler for that.
- **Two people** can have the same name and the same six digits (among a thousand that happens). They count as two only after all pages were asked for once more and nobody had moved meanwhile. Until then whoever is there twice has just moved, and is shown once.
- **The season** of the first page goes along with all others. `arena_ranking_over`: both lists go, the player reads why, and it begins at the top. While the page stands there it asks again when the month ends, not all phones in the same second, and every two minutes while a table is being made.
- **Rows** (`RankingColumns`): one `LongList` for each kind of piece, and all walk together. A thousand rows are 15 on the glass, and moving them builds nearly nothing (`WalkingIsCheap`).
- **A low glass** (`MenuDesk.IsLow`: small phone, tablet) has a lower podium and only the neighbour above, so that two whole rows stand there. It is asked with every picture.
- **Metal goes by the place**, not by the row: who shares the first place has gold too.
- **What is missing** is the rating of the nearest one above who has a better place. As much as that one has is enough, since equal ratings share a place. Last season has the reward there, if `OpenArena` told of that same month.
- **The change** since the week began stands below the place, never in the rating's column: there it reads as rating.
- **Nobody says why** somebody has no name: "Hidden player" and the same head under a hood for all of them. "No place yet" has the crest of the Masters. Both signs stand for nothing else in the game (`OwnSigns`).
- **Digits of one width** (`RankingRow.Cells`). Our font can do it by its feature tnum, but Unity's text has no switch for it. So each digit of a place and of a rating is a word of its own in a room of its own: `Rating.0/3` is the last digit in the fourth row. For larger words the kit lets each word grow as far as its own box goes, so each digit has a box after its own width and all of them stop at the same size (`LargeDigitsStayEven`). The change below a place ("+3") is one word: it belongs to its arrow, not to a column.
- **The first three** are cards (`card_podium`): the hero as large as the card, the place on the crest (1) or on a medal with our crystal (2, 3). The chin ends above the name on a high and on a low podium. The names are made up as in the test; heroes repeat, because the look has only four heads so far (`Things.Pick`).
- **Its pictures** are made by `Art/UiKit/Paint~/ranking.py` out of our own painted ones: `icon_hooded` (drawn), `icon_masters`, `medal`, `card_podium`, `bust` to `bust5`. Nothing was bought.
- `Fight` is the way back to the opponents: this page always lies on top of the Arena.

`ArenaApp.Ranking` (`RankingCalls`) counts as the server does. A test moves people between two answers there.


- `ArenaPlaces.Info` is the last answer. Every answer and every refusal brings the next one.
- `OpenArena` settles what waited, so it is a change: the same request goes out until it is answered. `ArenaNotes` keeps it for each player, also over a closed app. An answer to one that went out before may be old, so the page asks once more after it. It also asks again when a try comes back, when a fight or the season ends, and after ten minutes.
- `ArenaFights` puts the fight together with `ArenaSetup`, as the server does. Another fingerprint than `StartHash`: it does not begin, and the player is told to look for an update.
- The taps lie in the folder `arena-taps`, not in that of Resume: a battle and a fight of the Arena can be open at the same time. They go when the server knows the end, and with the account.
- `ArenaNotes` keeps two small files per player in the same folder: `ask-…`, the open `OpenArena`, until the player has read what it brought, and `end-…`, how a fight ended, until the server has answered. After a new start the Arena brings the player to `ArenaEndPage` when the server has already counted that end. "Later" there holds until he leaves the Arena.
- What can still stay untold, while the numbers are right on the next page: a fight that ran out and was settled by the job at the end of the season (`ArenaSeasonJob`), which answers no phone. One that was settled by a request that got no answer for more than a day, because then the phone may not send it again (`WaitingRequests.Longest`). And whatever a phone with a full disk had not told when the app was closed. An end that is older than a day is asked for under a new id, and the server can only say that the fight is over.
- `ArenaScreensFeature.Listen` puts itself before Results and Resume (`BattleOverlayFeature.Ended`, `TallyOf`, `MenuPlaces.First`). Only the order that was opened here is taken, every other fight goes on to them.
- Ruling R64: `ArenaSetup` has made "Boss only" On, and the switch in the fight goes by that, so it never sends "Boss only".
- A defeat here has no offer to go on for crystals. Whoever sets `BattleOverlayFeature.AskToContinue` says no to the stage `ArenaSetup.StageId`.

## Beside the recording

| Recording | Ours |
|---|---|
| Emblem and name above, tries as gems | the same place; what hangs at the top is 140 lower |
| Five even rows with the team at the right | the same, every 204. "Challenger", because nobody learns who another player is; a team of ours says so |
| Back and three buttons at the foot | Back, Rewards, medals with the way to their shop. The third place stays free |
| Ranking tabs | "Arena ranking" beside "New list". The podium is ours |

`ArenaScreenTests.Page` holds the measures.

## Pictures

`node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder]` after the tests: `Arena-page`, `Arena-teams`, `Arena-entrance`, `Arena-won`, `Arena-rewards`, `Arena-open`, and `Ranking-…` for each state of the ranking, with the longest names too. Unity draws `arena` and `arena-ranking`. The team page (`arena-teams` until T-187) and the window "Around you" have only the preview: the time for Unity's pictures is nearly used up (`NoPictureIsLeftOut`).
