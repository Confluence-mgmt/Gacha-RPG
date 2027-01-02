## T-273 The pages are light and full

**User:** Every part of the app has a bright painted place of its own color behind it, and a page with two rows is as full as one with ten

**Lane:** serial

**Read:** This file, rulings R59, R85, R120, `client/Assets/Game/Menu/README.md`, `client/Assets/Game/UiKit/README.md`

**Borrows:** All of it is ours: each ground is cut out of a painting we have already paid for. Nothing is bought, downloaded or painted

**Owns:** `client/Assets/Game/Menu/Logic/MenuFrame.cs`, `client/Assets/Game/Menu/Logic/BannerArt.cs`, `client/Assets/Game/UiKit/Logic/`, `client/Assets/Game/Quests/Logic/ExploringPage.cs`, `client/Assets/Game/Quests/Logic/StageListPage.cs`, `client/Assets/Game/Quests/Logic/EnergyPopUp.cs`, `client/Assets/Game/Home/Logic/MissionsPage.cs`, `client/Assets/Game/Home/Logic/GiftsPopUp.cs`, `client/Assets/Art/Banners/`, `docs/pictures/T-273/`

**Stays out of:** `Results/` and the big words (T-274), `PreparePage` and `Units/` (T-245), stickers, purchases, options and the first choice of a hero (T-272), rules, server

**Blocked by:** T-250, T-271, T-276

**Done when:**
1. Lists, menu, shop, missions and items: less than 45 of 100 points darker than 40, a mean near 60 with their words, clearly more detail than before, and no ground that looks pressed flat or is louder than what lies on it. Raid, Gifts, News, the pages of a summon and those of mere facts keep their dark ground, because blind judges liked them better so -> `LightPagesTests`
2. No page ends in nothing: under the lowest thing lies at most a quarter of the glass, on a small phone, a tall one and a tablet, also with the largest words -> `EmptyEnd`, asked by `PreviewFile` for every page that a test writes down
3. Few rows get higher, a long list stays as drawn, and no button is pulled -> `ListTests`
4. Each kind of mission has its color and says its name, and what it brings is the largest thing in its row -> `HomeTests`
5. Clouds go over the sky of Exploring, and stand with "less movement" -> `QuestScreenTests`
6. Before and after at 1080x1920, on a tall glass and on a tablet, seen by two blind judges: `docs/pictures/T-273/`

**Must-hold:** 1, 2

**Notes:** The first full comparison with the recording found our pages near black and half empty, and no check had said so: each looked at one picture, one word or one button, and none at the page.
