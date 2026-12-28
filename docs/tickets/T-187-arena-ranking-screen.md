## T-187 The page of the arena ranking

**User:** I see the best of the season, where I stand, and what is missing to the next place

**Lane:** serial

**Read:** This file, `docs/tickets/T-071*.md`, `client/Assets/Game/ArenaScreens/README.md`, `client/Assets/Game/UiKit/README.md`, `client/Assets/Game/PlayerNameScreen/README.md`, the row "Arena" in `docs/DESIGN_ADDON.md` 5, ruling R25

**Borrows:** `IArenaRankingService`, the plates and lists of the UI kit, the reporting of a name (T-174)

**Owns:** `client/Assets/Game/ArenaScreens/`

**Stays out of:** `server/`, `sim/`, `config/`

**Blocked by:** T-071

**Done when:**
1. From the Arena one tap leads to the ranking: this season and the last one, the first three on gold, silver and bronze plates, the own place always in sight with its neighbours → `RankingPageTests.ShowsThePlaces`
2. Pages come while one scrolls, nobody twice and nobody left out, also when the season changes in between → `RankingPageTests.PagesFit`
3. Who may not be shown stands there without a name; a name can be reported from here → `RankingPageTests.Nameless`, `RankingPageTests.CanBeReported`
4. Empty (a season has just begun), loading, no line and a refusal each say what is so and what one can do → `RankingPageTests.EveryState`
5. Pictures on a small phone, a tall phone and a tablet, with the longest names and numbers; a fresh judge gives at least 12 of 14

**Must-hold:** 2, 3
