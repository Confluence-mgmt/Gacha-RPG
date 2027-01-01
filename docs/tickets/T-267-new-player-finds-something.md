## T-267 Everything that is open early gives a new player something

**User:** Whatever I open in my first 15 minutes, I find something to do or to take, and I understand what it is

**Lane:** serial

**Read:** This file, rulings R110 to R120, `docs/pictures/T-254/long/README.md` on the branch `claude/T-254-first-play`, `client/Assets/Game/Story/README.md`

**Borrows:** All of it is ours: the goals of a stage (`StageBook`), the missions (`MissionBook`), the painted enemies of T-266, the signs of the kit. Nothing is bought, downloaded or painted

**Owns:** `config/missions.json`, `client/Assets/Game/ShopScreens/Logic/`, `client/Assets/Game/Quests/Logic/`, `client/Assets/Game/Home/Logic/MissionsPage.cs`, `client/Assets/Game/Story/`, the line of the rank in `client/Assets/Game/Results/Logic/ResultPage.cs`, `docs/pictures/T-267/`

**Stays out of:** the look of the kit, "What came", the bar of Enhance, Menu and results as pages (T-250), the fight itself (T-264), the team stage, the page of the drops and 1-1 to 1-3 (T-266)

**Blocked by:** T-266 (its branch is merged into this one: point 6 stands on its speakers)

**Done when:**
1. The first win of the stage that opens "Enhance equipment" gives what one enhancement of any piece costs, once for each account, booked by the server -> `FirstWinTests`
2. The shop begins with what can be paid now; what needs something that is not open stands below and says when it opens; each currency has a sign of its own; every thing says what it does -> `NewPlayerShopTests`
3. "Starter missions" are first steps with a small reward and a GO to the right page; days of play stand in Missions only -> `StarterStepsTests`, `EconomyTests`
4. Exploring opens on a tab that has something -> `ExploringOpensTests`
5. The enemy before a fight has his picture -> `FoePictureTests`. The order of team and story: see Notes
6. Everybody in a story scene lies whole on the glass or is cut at the waist, and nobody covers a face -> `SceneFitsTests`
7. A new rank is a moment of its own, once, and says what it gave -> `RankUpTests`
8. The words that nobody understood are plain -> `PlainWordsTests`
9. One sheet for each point, at 1080x1920, 1080x2400, 900x1600 and on a tablet: `docs/pictures/T-267/`

**Must-hold:** 1, 4, 5

**Notes:** Found by the robot that played the real app for 15 minutes on 1 January 2027.
