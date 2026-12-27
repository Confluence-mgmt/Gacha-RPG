## T-105 The book of purchases

**User:** What I paid for arrives exactly once, also when the app dies in the middle

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 3.1, 3.2, 3.8; `server/README.md`; `server/Game.Server/Privacy/README.md` and `PlayerSpending.cs`; spec 17, 18.2, 23

**Borrows:** The order both makers give: check, grant, then close at the store; purchase token as the key

**Owns:** `server/Game.Server/Purchases/`, `server/Game.Server.Tests/Purchases/`, `shared/Game.Contracts/Purchases/`, `server/Game.Server/Migrations/0026_purchases.sql`, `docs/decisions/<number>-purchases.md`

**Stays out of:** talking to Apple or Google (T-106, T-107), refunds (T-108), card, starter pack and direct buy (T-110, T-111), the app

**Blocked by:** T-103

**Done when:**
1. `StartPurchase` asks the gate and returns a purchase id without meaning; too young, wrong country, over the limit, leaving: a refusal in the form of R51, before any store is asked → `PurchaseStartTests.AsksTheGateFirst`
2. The same purchase, sent twice, at once from two phones, with new request ids or after the 7 days of the request ids, gives crystals once and the same answer → `PurchaseBookTests.TwiceGivesOnce`, red before
3. Purchase, crystals and monthly count are one change: a crash injected after each step leaves all or nothing, and the next try completes it → `PurchaseBookTests.CrashAnywhereLosesNothing`
4. A forged, altered, foreign or waiting purchase, or one for another product, gives nothing → `PurchaseBookTests.BadProofsGiveNothing`
5. The first purchase of each size gives double, once for each player and size, also in a race; all of it counts as paid → `PurchaseBookTests.FirstOfEachSizeIsDouble`
6. The crystals go to the player of our id; without an id to the player who delivers; if the gate refuses them it is refunded or held, never silently dropped → `PurchaseBookTests.TheRightPlayerGetsIt`
7. A sandbox purchase counts on a real server only for accounts marked as testers → `PurchaseBookTests.SandboxIsApart`
8. The store is told only after the booking; if that fails it is tried again, and an alarm rings before the three days end → `StoreClosingTests.TriesUntilItWorks`
9. A start without payment frees the limit after its time; money that comes later is booked all the same → `PurchaseStartTests.OldStartsAreFreed`
10. No call to a store happens inside a change → `PurchaseBookTests.NoStoreInsideAChange`
11. Export and deletion know the new tables; a payment for a deleted account is recorded and gives nothing → `PurchasePrivacyTests.ExportAndDeletion`

**Must-hold:** 1, 2, 4, 5

**Notes:** The stores stand behind one interface with one stand-in in the test project. `regions.json` stays closed; tests open it in a config of their own. The decision page is for the key of a purchase and the order of steps, which are hard to change later. Strict review (R11), attack tests only against 127.0.0.1. From the review of T-103, small checks in `tools/validator/MoneyCheck.cs` with a test each: `firstDouble` is the same on all open packs; ten and one no dearer than eleven singles; a price stands in a sane relation to its crystals; `waitingOpenHours` never longer than `paymentWaitDays` of `config/regions.json`, and not below 48; the pull price of a banner compared, not a fixed 50 (`MoneyCheck.cs:71`).
