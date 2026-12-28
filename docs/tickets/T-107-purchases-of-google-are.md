## T-107 Purchases of Google are checked

**User:** A forged Android purchase gives nobody crystals, and Google never takes a good one back after three days

**Lane:** parallel

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.2, 3.1, 3.5, 3.8; the interface of T-105; Google's pages on security, integration and one-time purchases

**Borrows:** Google's own .NET client `Google.Apis.AndroidPublisher.v3` (1.79.0.4359 seen on 27 Dec 2026)

**Owns:** `server/Game.Server/StoreGoogle/`, `server/Game.Server.Tests/StoreGoogle/`

**Stays out of:** `server/Game.Server/Purchases/`, notices, the app

**Blocked by:** T-105

**Done when:**
1. The server asks Google about each token; unknown, cancelled, foreign app, foreign product or another player's id: nothing is given → `GoogleProofTests.RefusesEveryForgery`
2. PENDING gives nothing and is neither acknowledged nor consumed; PURCHASED later gives once → `GoogleProofTests.WaitingGivesNothing`
3. The token is the key; a purchase without an order number works → `GoogleProofTests.WorksWithoutOrderNumber`
4. More than one piece in one purchase gives that many times → `GoogleProofTests.CountsPieces`
5. After the booking the server consumes; "already consumed" counts as done → `GoogleCallsTests.Consumes`
6. A purchase we must refuse is refunded and revoked at once, never left to run out → `GoogleCallsTests.RefundsWhatItRefuses`
7. Slow, down, too many questions: tried later, nothing lost → `GoogleCallsTests.AStoreThatFails`
8. A production server does not start with a stand-in address; keys never appear in a log → `GoogleSettingsTests.NoStandInOutsideAndKeysStaySecret`

**Must-hold:** 1, 2, 4

**Notes:** Packages pinned in `Directory.Packages.props`, rows in `docs/BORROWED.md`. Selling several pieces in one purchase stays switched off at the store; line 4 is for the case that somebody switches it on. Strict review (R11).

From the closing review of T-105: `GiveMoneyBackAsync` gets only token and product, `orders.refund` needs the order id: ask Google for it by token first; without an order id (Play Games rewards) there is nothing to give back, decide what happens. `PaidAt` is when it became PURCHASED, not when it began to wait. A production server refuses a stand-in store: this ticket builds and tests that. Google's 48 hours for cash are still to be confirmed on its own page.

From the attacker of T-105 (`PurchaseDesk.cs:83-89`, `PurchaseStarts.cs` `WaitsAsync`): two waiting Google purchases with the same start id share one count (needs an altered app, touches only the own limit and deletion). Remember which token the start waits for, and let only that one change or end it. Attack test first.
