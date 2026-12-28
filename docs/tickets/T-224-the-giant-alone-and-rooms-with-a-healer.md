## T-224 The giant can be fought alone, and rooms get a healer

**User:** I fight the giant alone when I like, and a room starts with a team that can win

**Lane:** parallel

**Read:** This file, `server/Game.Server/Progress/StageEntry.cs`, `config/raids.json`, `client/Assets/Game/RoomScreens/README.md`, R59

**Borrows:** What is there

**Owns:** `server/Game.Server/Progress/StageEntry.cs`, `client/Assets/Game/RoomScreens/`

**Stays out of:** any purchase, balance (T-134)

**Blocked by:** none

**Done when:**
1. Exploring, giant, Play alone, Battle starts the fight. Today the server says "It is not there any more", because the giant's line in `raids.json` makes it a stage for rooms only. The weekly raid keeps its own way in; the unlock of the giants still holds -> `TheGiantCanBeFoughtAlone`
2. A test walks over every stage that the app offers to one player, and the server lets each of them in -> `EveryOfferedStageCanBeEntered`
3. The room offers each player the unit that the room lacks (healer, tank, supporter, attacker) as the first choice instead of always the first of the team; each may still pick another
4. "Nobody heals" stands in the room in plain words while that is so, without blocking
5. Two bots with the default choice win the giant at least as often as a mixed team chosen by hand would, measured

**Must-hold:** 1, 2

**Notes:** Finds 1 and 4 of the tester Fights (default order won 0 to 15%, a full mix 100%). The giants are the main source for awakening.
