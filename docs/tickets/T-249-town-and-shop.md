## T-249 The town and the shop are places

**User:** I tap the large houses, and each offer has its own picture

**Lane:** serial

**Read:** This file, `docs/tickets/round-2-look.md` (the finds named below, with places and sizes), `docs/POLISH_GUIDE.md`, `docs/KIT.md`, R59, R85, R110, R112

**Borrows:** Pictures we already own and parts the kit already has

**Owns:** `client/Assets/Game/Town/Logic/TownPage.cs`, `client/Assets/Game/Town/Logic/TownPlaces.cs`, `client/Assets/Game/ShopScreens/`

**Stays out of:** any purchase, prices, offers, the money shop opening, pressure to buy

**Blocked by:** none

**Done when:**
1. The houses one can tap are the large and bright ones, with a readable plate and a sign when something waits -> `TownTests.ASignWhenSomethingWaits` (find 15)
2. The shop begins under the top bar, each group and offer has its own picture, the price is the largest word (find 13)
3. Fresh blind judges (pictures only, before and after in changed order): after is better on every changed page, at least 12 of 14 or only an artist's skin missing

**Must-hold:** 1

**Notes:** Round 2 of the test team, 1 January 2027, on commit a5891a12. The sizes in the finds are starting values: the picture decides.
