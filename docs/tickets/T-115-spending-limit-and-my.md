## T-115 Spending limit and my purchases

**User:** I can set how much I want to spend in a month, and find help when a purchase went wrong

**Lane:** parallel

**Read:** `client/Assets/Game/MenuPages/`; `IPrivacyService.SetSpendingLimit`; `docs/PURCHASES_AND_LINKING.md` 3.4

**Borrows:** Our own menu pages

**Owns:** `client/Assets/Game/MoneyPages/`

**Stays out of:** the rules of the limit (server, exists), refunds by us

**Blocked by:** T-105, T-108, T-113

**Done when:**
1. The page shows the limit, what is spent, what waits and what is left; lower counts at once, higher after the days that the server says → `LimitPageTests.LowerNowHigherLater`
2. It says that the limit counts US dollars by our list, and shows an example in the player's money → `LimitPageTests.SaysHowItCounts`
3. A pack above the limit says so before the store opens, with a way to this page → `LimitPageTests.StopsBeforeTheStore`
4. "My purchases" lists date, pack, state and what arrived, page by page → `PurchaseListTests.ShowsEachState`
5. "Deliver again" looks for unfinished purchases and says what it found; this is also the restore way for Apple's reviewers → `PurchaseListTests.DeliversAgain`
6. Help for a refund leads to the page of the right store → `PurchaseListTests.LeadsToTheStore`

**Must-hold:** 1, 4, 5

**Notes:** Needs one more reading call in the contracts of T-105; if it is not there yet, it comes with this ticket. Normal review.

**From the review of T-108:** no call shows the player a refunded purchase yet.
