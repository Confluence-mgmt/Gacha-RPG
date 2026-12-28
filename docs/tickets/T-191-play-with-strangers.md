## T-191 Play with strangers, and borrow a hero

**User:** I fill a room in seconds without knowing anybody

**Lane:** parallel

**Read:** This file, spec 13.1, 13.2 and 13.5, `client/Assets/Game/RoomScreens/README.md`, `server/Game.Server/Matching/README.md`, T-059, R25

**Borrows:** The server finds strangers since T-059 (`IMatchHub`); the app has rooms for friends, guild and code (T-082)

**Owns:** `client/Assets/Game/RoomScreens/`, `strings/text/rooms.en.json`, `server/Game.Server/Rooms/`, `server/Game.Server/Social/`, `shared/Game.Contracts/Rooms/`, `shared/Game.Contracts/Social/`

**Stays out of:** `server/Game.Server/Matching/` as far as it does what is needed, `client/Assets/Game/BattleOverlay/`

**Blocked by:** none

**Done when:**
1. "Anyone" stands beside friends, guild and code; the search shows how long it takes, can be left, and never takes energy when it finds nobody → `StrangerTests.FindAndLeave`
2. After the waiting time of the spec borrowed heroes fill the room, marked as such → `StrangerTests.BorrowedHeroes`
3. A bad line, a closed app, a room that is full or gone by the time you arrive: each says what happened and leads on → `StrangerTests.ABadLine`
4. Friends with an open room show it in the list, and only to whom the room is open → `FriendRoomTests.ItIsSeen`
5. After a fight together each player is praised for the one thing they did best, worked out by the server from the checked fight → `PraiseTests.OneEach`
6. Blocked players never meet through the search → `StrangerTests.Blocked`
7. Judged blind on the small, tall and tablet picture: 12 of 14 or more (R25)

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. T-153 waits for this one: both change the page of a fight together.
