## T-103 The price list for real money

**User:** The founder can change what a pack costs and gives in one file, and a mistake in it never reaches a player

**Lane:** parallel

**Read:** Spec 9.1, 9.4, 11.1, 11.4; `config/README.md`; `shared/Game.Config/Goods.cs` and its tests; `config/shop.json`

**Borrows:** Our own `config/shop.json` and its checks; price tiers as both stores have them

**Owns:** `config/money.json`, `config/schemas/money.schema.json`, `shared/Game.Config/Money.cs`, `shared/Game.Config.Tests/MoneyConfigTests.cs`

**Stays out of:** the server, the app, `config/shop.json`

**Blocked by:** none

**Done when:**
1. The six packs, the two direct buys, the Monthly Card and the Starter Pack stand in the file with the numbers of spec 11.4 → `MoneyConfigTests.TheListIsTheSpec`
2. Each offer has an id of ours, one product id for each store, the price in US cents, what it gives, and whether its content is random; product ids are unique → `MoneyConfigTests.IdsAreUnique`
3. A product id that was ever on main never changes its meaning and never disappears, because a purchase can arrive late; an offer is closed instead → `MoneyConfigTests.OldProductsStay`
4. The validator refuses a bigger pack that is worse per crystal, a direct pull that differs from the crystals of its banner, an unknown item and a price of zero → `MoneyConfigTests.RefusesBadLists`, each case red before
5. The times are in the file too: how long a start stays open, how long a waiting one, when the alarm before Google's three days rings → `MoneyConfigTests.TimesAreThere`

**Must-hold:** 1, 5

**Notes:** A few lines in `ConfigFiles.cs`, `ConfigLoader.cs`, `GameConfig.cs` and `config/README.md`: list them in the report. Prices in local money come from the store, never from this file. Normal review.
