## T-110 Monthly Card and Starter Pack

**User:** I buy the card once and get its crystals for 30 days, also those of days on which I did not play

**Lane:** parallel

**Read:** Spec 11.4; `docs/PURCHASES_AND_LINKING.md` 3.2, 3.3; T-105 and T-108; `server/Game.Server/Summon/SummonBook.cs` (how a player chooses a 5★ unit today); `server/Game.Server/Daily/`

**Borrows:** The monthly card of other gacha games; the rule of Apple that bought currency does not expire

**Owns:** `server/Game.Server/Packs/`, `server/Game.Server.Tests/Packs/`, `shared/Game.Contracts/Packs/`, `server/Game.Server/Migrations/<number>_packs.sql`

**Stays out of:** the daily login gifts, the odds of banners, the app

**Blocked by:** T-105, T-108

**Done when:**
1. The card gives 10 crystals now and 2 on each of 30 game days, 70 in all, once a day; missed days come together at the next start → `MonthlyCardTests.GivesAllSeventy`
2. A second card while one runs adds 30 days and never gives 4 a day → `MonthlyCardTests.TwoCardsAreOneAfterTheOther`
3. Changing the clock of the phone or two phones at once gives nothing extra → `MonthlyCardTests.OncePerDay`
4. The Starter Pack can be bought once; a second start is refused before the store; a second payment that comes all the same is refunded on Google and held for support on Apple → `StarterPackTests.OnlyOnce`
5. The choice ticket gives one unit from the pool of the config, once, and shows the pool before the purchase → `StarterPackTests.ChoiceTicket`
6. A refund ends the card and takes the crystals received so far; the units of a refunded starter pack stay, its crystals are owed, and an unused ticket goes → `PackRefundTests.TakesWhatWasReceived`
7. All these crystals count as paid → `MonthlyCardTests.CountsAsPaid`
8. The new tables are in export and deletion → `PackPrivacyTests.TablesAreKnown`

**Must-hold:** 1, 4, 5

**Notes:** The card is a purchase that ends, not a subscription of the store: nothing renews by itself. Strict review (R11).

From the closing review of T-105: an offer cannot refuse yet. "Only once" needs a small hook in `PurchaseStarts.WhyNot` and `PurchaseDesk.WhyNotAsync` with a new `WhyHeld` number; this ticket may touch `Purchases/` for that. No existing row changes.
