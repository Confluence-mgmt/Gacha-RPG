## T-271 The town, and the length of a summon

**User:** Nobody tiny stands in the air in my town, eleven heroes come in the time of a deep breath and not of a film, I see at once who is new, and a thing in my bag tells me what it is for and takes me there

**Lane:** serial

**Read:** This file, rulings R59, R83, R85, R87, R120, `docs/DESIGN_ADDON.md` 8, `client/Assets/Game/SummonScreens/README.md`

**Borrows:** All of it is ours. Nothing is bought, downloaded or painted

**Owns:** `client/Assets/Game/SummonScreens/`, `client/Assets/Game/Town/`, `client/Assets/Game/Home/Logic/ItemsPage.cs`, `client/Assets/Game/Equip/Logic/ColumnsPage.cs`, the texts of these pages, `docs/pictures/T-271/`

**Stays out of:** the pictures of things (T-267), `KitScreen` and `CanvasSurface` (T-270), fights (T-264)

**Blocked by:** T-250, T-267

**Done when:**
1. In the town nobody stands over the edge of an island, nobody is smaller than a person one can read, and no light ends in an edge -> `TownPictureTests`, `CutOutTests`
2. Eleven heroes take at most 14 s, also when all of them have 5 stars and are new; only a second Ascended one adds his own time -> `RevealTests`
3. One tap goes on at once. Skip leads to all of them, and stops only for an Ascended one, for the one of the banner when he is new, or for an item of 5 stars that is new -> `RevealTests`
4. "New" can be read on the hero and in "What came" -> `RevealTests`
5. Each thing in the bag that has a use says it and has a button that leads there; a place that is not open yet says why -> `HomeTests`
6. Nobody without a drawing can come to a player: pools, gifts, packs, starters, stages, arena, openings, shops -> `NobodyUndrawnTests`
7. Before and after at 1080x1920, on a tall glass and on a tablet: `docs/pictures/T-271/`

**Must-hold:** 2, 3

**Notes:** Found by a robot that played the real app. The times of the add-on were made for 3, 4 and 5 stars. Since R83 every hero has 5, so each of eleven got the long show that was meant for one.
