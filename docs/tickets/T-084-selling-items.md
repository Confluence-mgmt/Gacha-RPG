## T-084 Selling items

**User:** Sells items he does not need for gold, or lets that happen by itself

**Lane:** parallel

**Read:** This file is enough, with `server/README.md` and the README of `Equipment/` and `Box/`. Rulings that apply:

- R51: One form for refusals
- R59: The recording has "Auto sell" in the menu and "Sell" beside the units
- R61: Only items are sold, see there

**Borrows:** What is there: the change handler, `Box/`, `Wallet/`, the preview form of `Equipment/`, `TestServer`

**Owns:** `server/Game.Server/Selling/` `server/Game.Server.Tests/Selling/` `shared/Game.Contracts/Selling/` `server/Game.Server/Data/Migrations/0022_*`, the key `sellGold` in `equipment.rules.stars` with schema, type and validator, and one call where drops of a battle or a room are placed

**Stays out of:** The rules of other features, `client/`

**Blocked by:** T-048, T-055

**Done when:**
1. Sells 1 to 100 items in one change: gone from the box, gold by stars and by nothing else, once also when the request comes again → `SellTests.Once`
2. Refuses the whole list when one is locked, worn by a unit of any saved team, not theirs, listed twice or gone, and says which → `SellTests.NothingByMistake`
3. The preview says the same number as the sale and runs the same rule → `SellTests.PreviewIsTheSale`
4. By itself: a choice of the player, off at first, for 3-star and for 4-star items that come out of battles and rooms. Only copies without a break of kinds that the player already has. The result names what was sold and for how much. Never an item that is a reward of a goal, the mail, a shop, an event, crafting or a guarantee → `SellTests.ByItself`
5. An item that is sold while somebody puts it on, enhances or locks it on another phone: one of them wins, the other is told → `SellTests.TwoPhones`
6. The gold of a free stage played over and over stays under what the gold stage gives for the same time → `SellTests.NoGoldMine`
7. Export and deletion of the account know the choice → `SellTests.Privacy`

**Must-hold:** 1, 2, 5

**Notes:** Strict review (R11): it takes away and gives. Everything of value is decided by the server (law 1). Nothing granted or charged twice (law 5). No number in code (law 4). Lock everything that a step touches before comparing it. The screens come with T-079 (sell) and T-081 (option).

**Copied from the review of T-055:** 1-1 gives two items for sure on every win and is free in the first week, so the box (1,000) fills and the rest goes to the mail without end.
