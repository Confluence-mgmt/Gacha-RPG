## T-086 One database connection at a time

**User:** The guild page and the season's end work also when everybody comes at once

**Lane:** parallel

**Read:** This file, `server/README.md` (transactions, pool, lock order), `server/Game.Server/Social/README.md`, `server/Game.Server/Arena/README.md`

**Borrows:** The way of T-059: ask one thing after the other, `Matching/` `LivePhoneTests.AJoinNeedsOneConnection`

**Owns:** `server/Game.Server/Social/GuildService.cs` `server/Game.Server/Rooms/RoomGuild.cs` `server/Game.Server/Admin/NumbersJob.cs` `server/Game.Server/Arena/ArenaSeasonJob.cs` and their tests

**Stays out of:** `server/Game.Server/Matching/` (T-059), `config/` (T-055)

**Blocked by:** none

**Done when:**
1. `GetGuild` never holds a connection while it opens another. Today it holds the view of the page while `RoomGuild.OpenAsync` opens one in `RoomDoor.SeenAsync`: with as many calls at once as the pool has connections, all of them wait for 15 s, and the whole server with them → `GuildConnectionTests.PagesAtOnceWithASmallPool`, red before
2. The two jobs do not either, or it is written there why it cannot stop anything (one at a time, and the pool is larger) → tests with a pool of one, or the README
3. A rule finds the next one by itself: a test or debug switch that fails when one unit of work holds a connection and opens another; known exceptions by name → `OneConnectionTests`
4. What the page shows stays right: a room that closed meanwhile is not shown, blocked players stay hidden → the tests of today

**Must-hold:** 1

**Notes:** Found by the builder of T-059 while reading all places that open a connection; the list may not be complete, so criterion 3 is the real fix. Strict review (R11) is not needed, a normal one is.
