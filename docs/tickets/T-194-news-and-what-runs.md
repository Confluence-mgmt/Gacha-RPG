## T-194 News, and what runs just now

**User:** I open the game and see what is new, what runs and what has opened for me

**Lane:** parallel

**Read:** This file, spec 5.2 and 14.2 (News), `client/Assets/Game/Menu/README.md` line 79, `client/Assets/Game/Home/README.md`, R25, R43

**Borrows:** `MenuPlaces.AddBanners` and the places `Event` and `News` that nobody fills; T-114 fills the money offers

**Owns:** `client/Assets/Game/News/`, `strings/text/news.en.json`, `config/news.json`, `config/schema/news.schema.json`, `server/Game.Server/News/`, `server/Game.Server.Tests/News/`, `shared/Game.Contracts/News/`

**Stays out of:** `client/Assets/Game/Home/` (T-189), `Quests/` (T-190), `SummonScreens/`

**Blocked by:** none

**Done when:**
1. News come from a config file the server serves, with a beginning and an end, so that no new app is needed → `NewsTests.FromTheConfig`
2. Home shows running events and open summon banners with the time that is left and leads there with one tap; one that is over is gone → `RunsNowTests`
3. What has opened since the last visit (arena, rooms, guild) is said once, with one tap to it, and never twice on one phone → `NewlyOpenTests.Once`
4. A page of news with pictures out of our own look, read marks, and nothing in it that can carry foreign code or links → `NewsPageTests`
5. Nothing of it shows during the first session (T-189) → `NewsTests.NotInTheFirstSession`
6. Judged blind on the small, tall and tablet picture: 12 of 14 or more (R25)

**Must-hold:** none

**Notes:** Found on 28 December 2026 by comparing the spec with the app: nothing covered it. 
