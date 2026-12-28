## T-112 Purchases on the admin page

**User:** Support can see what a player paid, what arrived and what was refunded

**Lane:** parallel

**Read:** `server/Game.Server/Admin/README.md`, `DailyNumbers.cs`, `PlayerPanels.cs`; T-105 and T-108

**Borrows:** Our own player panels and daily numbers

**Owns:** `server/Game.Server/PurchaseDesk/`, `server/Game.Server.Tests/PurchaseDesk/`, `server/Game.Server/Admin/Pages/Purchases.cshtml`, `server/Game.Server/Admin/Pages/Purchases.cshtml.cs`

**Stays out of:** refunding by hand, changing a purchase

**Blocked by:** T-105, T-108

**Done when:**
1. The page of a player shows purchases, refunds, crystals owed and the monthly limit, without a token or signature → `PurchaseDeskTests.ShowsNoSecrets`
2. A purchase can be found by the order number that a player reads from the receipt → `PurchaseDeskTests.FindsByReceipt`
3. Held purchases and closings at the store that are late stand in a list; giving a held one to a player works once, through the normal booking, and is in the admin log → `PurchaseDeskTests.HeldOnesAreGivenOnce`
4. The daily numbers show sales in US cents, refunds, waiting purchases and debts; sandbox stands apart → `PurchaseNumbersTests.AddUp`
5. All unspent paid crystals on a chosen date can be read, and agree with the ledger → `PurchaseNumbersTests.PaidBalanceAtADate`
6. An account can be marked as a tester, with a line in the log → `PurchaseDeskTests.TestersAreLogged`

**Must-hold:** 1, 4

**Notes:** Money here is our price list in dollars, not what the stores pay out: the page says so. A few lines in `_Layout.cshtml`. Strict review (R11), because of line 3.

**From the review of T-108:** support must see refunds that wait or failed, and undo one.
