## T-101 A page that was left by going forward does nothing more

**User:** Nothing happens to their equipment, and no window opens, from a page they have already left

**Lane:** parallel

**Read:** This file, `client/Assets/Game/Menu/README.md`, `client/README.md`

**Borrows:** T-077, T-079, T-090

**Owns:** `client/Assets/Game/Menu/Logic/` `client/Assets/Game/Equip/` and the lines of other pages that rest on `Left()`

**Stays out of:** the server, `client/Assets/Game/HandOver/`

**Blocked by:** T-090, T-099

**Done when:**
1. "Auto equip" stops, or goes on where the player sees it, when the player steps forward between two sends; its Back never hits another page → `EquipTests.AutoEquipEndsWithThePage`
2. The keyboard closes when the player goes forward, on the page for the number of parts and on the guild's page → `MenuWayTests.TheKeyboardGoesWithThePage`
3. One question of the menu says whether a page is the one shown, and every page that works on after an answer asks it. A test looks for pages that keep a flag of their own instead → `ProjectRulesTests.PagesAskTheMenuWhetherTheyAreShown`

**Must-hold:** 1

**Notes:** `MenuPage.Left()` comes only when a page is closed, not when another one is put on top. Found by the reviewer and the builder of T-090, by reading (`Equip/Logic/ColumnsPage.cs`, `GridPage`, `GuildPlacePage`): first show it red.
