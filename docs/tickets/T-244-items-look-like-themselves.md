## T-244 Items look like themselves

**User:** My Breach Spear is a spear everywhere, not a red sword

**Lane:** serial

**Read:** This file, `docs/tickets/round-2-look.md` (the finds named below, with places and sizes), `docs/POLISH_GUIDE.md`, `docs/KIT.md`, R59, R85, R110, R112

**Borrows:** Pictures we already own and parts the kit already has

**Owns:** `client/Assets/Game/Equip/`, `client/Assets/Game/Menu/Logic/Things.cs`, `client/Assets/Game/Town/Logic/ForgePage.cs`, `client/Assets/Game/Town/Logic/AlchemistPage.cs`

**Stays out of:** any purchase, the unit page, rules of items

**Blocked by:** none

**Done when:**
1. Each item has one picture of its own, the same in the fight, in lists, on its page and in the forge; an item in config without a picture turns a test red -> `ItemPictureTests.EveryItemHasItsOwn` (find 1)
2. The page of an item is full and lit: ground, large picture, values over its foot, time and Break side by side, next level and Enhance (find 10)
3. Growing pages give tall glasses' room to the item (find 20, items)
4. Nothing that can be given shows its id: a thing without a word turns a test red -> `ThingsTests.EveryThingHasAWord` (find 24, gifts)
5. Fresh blind judges (pictures only, before and after in changed order): after is better on every changed page, at least 12 of 14 or only an artist's skin missing

**Must-hold:** 1, 4

**Notes:** Round 2 of the test team, 1 January 2027, on commit a5891a12. The sizes in the finds are starting values: the picture decides.
