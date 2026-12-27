# ArenaScreens: the Arena

`ArenaPlaces.Arena()` is the place `Arena` of Home and of the town. It needs the unlock `Arena` and goes with the switch `Arena`. The server decides everything of value (`server/Game.Server/Arena/README.md`); the pages ask and show.

| Page | What | Server |
|---|---|---|
| `ArenaPage` | class and way to the next one, season, tries, defense team, the opponents, medals and their shop | `OpenArena`, `SetDefense`, `FindOpponents` |
| `ArenaTeamPage` | the team of the opponent, the own one, Auto, Fight | `GetConfigVersion`, `StartArena` |
| `EntrancePopUp` | both teams come in and stand for 1.5 s, a tap skips it. Meanwhile the fight is put together | nothing |
| `OpenFightPopUp` | a fight that was begun and never ended: go on, or give up | `GetArenaFight`, `GiveUpArena` |
| `ArenaEndPage` | how it ended, medals, badge or rating | `FinishArena` |
| `ArenaRewardsPopUp` | a win, the next ranks, the season, the last season | nothing: `config/arena.json` and the last answer |

The ranking is T-071 and brings its own tab.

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
| Ranking tabs | T-071 |

`ArenaScreenTests.Page` holds the measures.

## Pictures

`node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder]` after the tests: `Arena-page`, `Arena-teams`, `Arena-entrance`, `Arena-won`, `Arena-rewards`, `Arena-open`. Unity draws `arena` and `arena-teams`.
