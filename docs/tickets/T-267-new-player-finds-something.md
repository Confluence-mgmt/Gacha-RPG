## T-267 Everything that is open early gives a new player something

**User:** Whatever I open in my first 15 minutes, I find something to do or to take, and I understand what it is

**Lane:** serial

**Read:** This file, rulings R110 to R120, `docs/pictures/T-254/long/README.md` on the branch `claude/T-254-first-play`, `client/Assets/Game/Story/README.md`

**Borrows:** All of it is ours: the goals of a stage (`StageBook`), the missions (`MissionBook`), the painted enemies of T-266, the signs of the kit. Nothing is bought, downloaded or painted

**Owns:** `config/stages.json`, `config/missions.json`, `config/shop.json`, `config/story.json`, `config/schemas/` (the field `first`, the two counts), `config/README.md`, `strings/names.en.json`, `strings/text/first_session.en.json`, `strings/text/home.en.json`, `strings/text/menu.en.json`, `strings/text/menu_pages.en.json`, `strings/text/news.en.json`, `strings/text/quests.en.json`, `strings/text/results.en.json`, `strings/text/shop.en.json`, `strings/text/summon.en.json`, `strings/text/units.en.json`, `shared/Game.Config/Story.cs`, `shared/Game.Config/Enums.cs`, `shared/Game.Config.Tests/ProgressConfigTests.cs`, `shared/Game.Strings.Tests/`, `sim/Game.Sim.Tests/FromConfig/ConfigKit.cs`, `server/Game.Server/Daily/`, `server/Game.Server/Progress/`, `server/Game.Server/Equipment/EquipmentService.cs`, `server/Game.Server.Tests/Daily/`, `server/Game.Server.Tests/Progress/`, `server/Game.Server.Tests/Shops/ShopStartTests.cs`, `tools/economy/`, `tools/validator/ProgressCheck.cs`, `tools/validator/LinkCheck.cs`, `tools/art/post/cutouts.json`, `client/Assets/Art/UiKit/Paint~/things.py` and the signs it draws, `client/Assets/Game/Menu/Logic/Things.cs`, `client/Assets/Game/ShopScreens/`, `client/Assets/Game/Quests/`, `client/Assets/Game/Home/`, `client/Assets/Game/Story/`, `client/Assets/Game/Equip/`, `client/Assets/Game/Units/Logic/KitWords.cs`, `client/Assets/Game/Units/Tests/Logic/UnitPageTests.cs`, `client/Assets/Game/Town/Tests/`, `client/Assets/Game/Results/` (the line of the rank and its moment), `client/Dotnet/Tests/FirstFindsTests.cs`, `client/Dotnet/Tests/FirstPowderTests.cs`, `client/Dotnet/Tests/GearBeforeTheFightTests.cs`, `client/Dotnet/Tests/HelpTests.cs`, `client/Dotnet/Tests/NewPlayerPicturesTests.cs`, `client/Dotnet/Tests/NewPlayerShopTests.cs`, `client/Dotnet/Tests/PlainWordsTests.cs`, `client/Dotnet/Tests/SceneFitsTests.cs`, `client/Dotnet/Tests/StarterStepsTests.cs`, `client/Dotnet/RealServer/`, `docs/pictures/T-267/`

**Stays out of:** the look of the kit, "What came", the bar of Enhance, Menu and results as pages (T-250), the fight itself (T-264), the team stage, the page of the drops and 1-1 to 1-3 (T-266)

**Blocked by:** T-250, T-266

**Done when:**
1. The first win of the stage that opens "Enhance equipment" gives what one enhancement of any piece costs, once for each account, booked by the server -> `FirstWinTests`
2. The shop begins with what can be paid now; what needs something that is not open stands below and says when it opens; each thing has a picture of its own, by what is in the files, and no offer looks like its price; every thing says what it does -> `NewPlayerShopTests`, `ThingsTests`, `ShopStartTests`
3. "Starter missions" are first steps with a small reward and a GO to the right page; days of play stand in Missions only -> `StarterStepsTests`, `EconomyTests`
4. Exploring opens on a tab that has something -> `ExploringOpensTests`
5. The enemy before a fight has his picture -> `FoePictureTests`. The order of team and story: see Notes
6. Everybody in a story scene lies whole on the glass or is cut at the waist, and nobody covers a face -> `SceneFitsTests`
7. A new rank is a moment of its own, once, and says what it gave -> `RankUpTests`
8. The words that nobody understood are plain -> `PlainWordsTests`
9. One sheet for each point, at 1080x1920, 1080x2400, 900x1600 and on a tablet: `docs/pictures/T-267/`

**Must-hold:** 1, 4, 5

**Notes:** Found by the robot that played the real app for 15 minutes on 1 January 2027.

**Decided while building:**
- The gift is a new field `first` at a stage of the story (its first win, paid in the same change as the goals). No migration: "won" is saved already, so it cannot be paid twice. An account that had won 1-5 before this does not get it.
- Two new things that a mission can count: `item_worn` and `item_grown`. Rewards are gold, books and powder, never crystals, which are counted out for the first month.
- The shop had nothing for gold, so there is a small counter of its own, `sh_smith`, "Camp Store". The economy simulator finds nothing new with it.
- Team first, then story, then the fight: it breaks no lesson, because the first session has its own page for its scene. The scene opens with the tap on Battle and its end leads into the fight. Nothing is paid before that.
- Three equal enemies are too small side by side on a low screen: the first stands there large, the names say the rest.
- Not done: the giants in the story stay larger than the glass, and Oriel (chapter 2) is not whole when she stands at the left. Kaeda still smiles in a grave scene: there is no other painting of her.
- T-250 is joined: what a thing does and from which rank it can be paid stand in the `About()` of its calmer window.
- 31 signs are new (`Paint~/things.py`), put together from painted ones of ours or drawn by code: two things had one file under two names. Only the books, stones and fragments of the elements share one, each in the color of its element.
- `item_worn` counts a piece that nobody was wearing, so one piece on and off counts twice. To count pieces never worn would need a new column for 500 gold that come once.
- Shared with T-269, which owns the folder and is being built at the same time: four files in `client/Assets/Game/SummonScreens/Logic/` (`BannerView.cs`, `PullsBefore.cs`, `Say.cs`, `TextIds.cs`: words only) and two tests there (`RatesPageTests.cs`, `SummonScreenTests.cs`). Whoever is merged second joins them.
- After the approval, in a pull request of its own: the Arena had the file of Equipment and the Shop that of the prize, so both have their own, and `ThingsTests` holds all signs of the kit. The chest stays in the Shop's sign, because the tab at the foot is painted with it. The seeds carry a cross, a sword or a shield, and the rope is light.
