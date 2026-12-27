# RaidScreens: the raid of the week

`RaidPlaces.Raid()` is the place `Raid` of Home. Everybody may look, also who cannot play it yet: then the two large buttons are dull and say what is missing.

| Page | What | Server |
|---|---|---|
| `RaidPage` | who is how far: wins or damage, the best, friends, or the own two weeks. Own row under the list, "Open a raid", "Join a raid" | `GetWeeklyRaid`, `GetWeeklyRaidRanking` |
| `LevelsPage` | what is different this week, and the five levels with rewards and energy | nothing: it has the answer of the page |
| `RewardsPopUp` | what each level gives, what is left of the week | the same |

A level leads to `OpenPage` of RoomScreens with its stage, "Join a raid" to `JoinPage`. The room, the fight and the results are there (`RoomScreens/README.md`).

- Each ranking is asked for once while the page stands there. When the week ends, the page asks once by itself.
- A player with the tag 0 is "A player". The server does not say why he is not shown, and neither does the page.
- A rule that this app has no words for stands there with its id: `raid.rule.[id]` in `strings/text/raid.en.json`. `EveryRuleHasWords` goes red for one of the config without words.
- A level that this app does not know is dull and says that there is a newer version.

## Beside the recording (docs/REFERENCE_TOUR.md, "Raid")

| Recording | Ours |
|---|---|
| Title plate with the tries, picture of the boss | the plate with the full wins, picture with name and time. One picture for all bosses until they are drawn |
| Two tabs, three small tabs, rows every 134, own row in its color | the same places; what hangs at the top is 140 lower, what stands at the foot keeps its distance from it, and the list takes the rest |
| Two large buttons, each with a line of help | the same |
| Rewards at the left, exchange at the right | Rewards; at the right the Raid Cores, which lead to Evolve, where they are used. We have no shop for them |
| No Back, tabs at the foot | the same |

`RaidScreenTests.Page` holds the measures.

## Pictures

`node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder]` after the tests: `Raid-page`, `Raid-damage`, `Raid-me`, `Raid-rewards`, `Raid-levels`. Unity draws `raid` and `raid-levels`.
