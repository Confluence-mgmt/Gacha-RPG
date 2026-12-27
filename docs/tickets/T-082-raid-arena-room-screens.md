## T-082 Raid, arena and rooms

**User:** Fights with and against others

**Lane:** parallel

**Read:** This file, `docs/REFERENCE_TOUR.md` (the measures) and the recording it names, at the seconds of these screens. Spec 12.1 and 13, add-on 6.6. Rulings that apply:

- R59: The build of every screen follows the recording one to one, the pictures are ours
- R58: One plain look now. The look itself comes in T-076
- R28, R30: Look, never copy. The reference stays outside the repo
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity runs after the merge

**Borrows:** Parts and tokens of T-040, the net code of T-007

**Owns:** `client/Assets/Game/RoomScreens/` `client/Assets/Game/ArenaScreens/` `client/Assets/Game/RaidScreens/`

**Stays out of:** `client/Assets/Game/Menu/`, `client/Assets/Game/BattleOverlay/`

**Blocked by:** T-050, T-057, T-061, T-085, T-077, T-078

**Done when:**
1. Raid page with rankings, own row, start, join, rewards, exchange → `RaidScreenTests.Page`
2. Room: open, invite, join by code or from the list, change the unit, stickers and quick words, ready, start → `RoomScreenTests.TheWholeWay`
3. A guest is ready two taps after an invite → `RoomScreenTests.TwoTaps`
4. Lost line, host gone, kicked, room closed: each says what happened and leads on → `RoomScreenTests.WhatWentWrong`
5. Arena: opponents, the entrance of both teams, fight, medals, shop → `ArenaScreenTests.TheWholeWay`
6. Captures, each beside its second of the recording, outside the repo: every part has its partner in the same place, and no picture, frame or word is theirs → `client/Assets/Game/RoomScreens/README.md`

**Must-hold:** none

**Notes:** Texts in a file of its own, see T-077. The ranking of the arena is T-071: its tab comes with it. Everything of value is decided by the server; the screen asks and shows (law 1). Words only from `/strings`. A feature that is switched off or not unlocked says so in the words of the server. A thing of the recording that we do not have gets no button, its place stays free. In an arena fight a tap on "Boss only" is sent as On (`server/Game.Server/Arena/README.md`, R64).

**Allowed on 27 December (law 2):** part 3 moves the setup of an arena fight unchanged from `server/Game.Server/Arena/ArenaFight.cs` to the new shared file `ArenaSetup.cs` beside `RaidSetup`, in a commit of its own. T-132 and T-133 come later and join it.
