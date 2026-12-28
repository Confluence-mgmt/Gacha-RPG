## T-109 The stores' notices reach us

**User:** A purchase paid at the kiosk arrives although my app is closed

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 2.1, 2.2, 3.1, 3.3; `server/Game.Server/Admin/AdminHost.cs` as the example of a second door; `server/README.md` on jobs

**Borrows:** Apple's Notifications V2 and history calls; Google's Pub/Sub and voided purchases; our own `AdminHost`

**Owns:** `server/Game.Server/StoreNotices/`, `server/Game.Server.Tests/StoreNotices/`, `server/Game.Server/Migrations/<number>_store_notices.sql`

**Stays out of:** booking and refund rules, setting up the stores (T-122, T-123)

**Blocked by:** T-106, T-107, T-108

**Done when:**
1. Apple's notices enter through a web door with a port of its own that knows this one address, a size limit and a rate limit → `AppleDoorTests.OnlyOneAddress`
2. An unsigned or forged notice changes nothing and learns nothing; an unknown kind is kept and answered with success → `AppleDoorTests.RefusesForgeries`
3. A notice is stored before it is answered, and handled once, also after a crash → `NoticeTests.KeptThenHandledOnce`
4. Google's notices are fetched by us, so no second public door is needed; each only makes us ask Google about that purchase → `GoogleNoticeTests.OnlyAHint`
5. Paid, waiting then paid, cancelled, refund, partial refund and refund taken back lead to the same result as through the app, in any order → `NoticeTests.AnyOrderSameEnd`, many random orders
6. A job asks both stores for what we missed: started purchases, Apple's history of notices and refunds, Google's voided purchases of 30 days → `CatchUpTests.FindsWhatWasLost`
7. If the job did not run for some days it takes up where it stopped, and warns before Google's 30 days are over → `CatchUpTests.GoesOnAfterAGap`
8. Questions about a player's use (Apple) and reviews of chargebacks (Google) are kept for the admin page and not answered → `NoticeTests.NoPlayDataLeaves`

**Must-hold:** 1, 2, 4

**Notes:** Google suggests push; fetching costs a little more and leaves one door less open. Line 8 follows decision 4. If the PR grows beyond 60 files, the catch-up job (6, 7) becomes a PR of its own. Strict review (R11).

**From the reviews of T-107 (28 December):** two waiting purchases with one start id count twice against the limit of the player, and if one is cancelled the count is 0 and the pack free while the other still waits: no money is lost, only the own limit and the hold on a deletion. Needs a migration. One test that a wrong `IsDevelopment()` in `GoogleFeature.cs` is noticed. README of StoreGoogle: the right for one app is "View financial data"; add payments profile, test track build, `Purchases:Testers`, 200,000 calls a day.

**From the attack on T-107 (28 December):** a purchase without our id, delivered before the age question is answered, is refunded for good and a promo code is lost: hold it until age and country are known. A server without Google settings takes closings from the one that has them. A held purchase keeps its old piece count (3 stored, 2 given). Nothing here may be open when the shop opens (T-127).

**From the last review of T-113:** decide whether a purchase of Apple that ends as `NotPaid` is ever finished; today it stays in the store's list.

**From the review of T-108:** call only `RefundJob.SayAsync`, with the moment before the store was asked. Who runs support cannot undo a refund; only `SayAsync` with share 0 does.

**From the repair of T-108:** if Google takes back the refund of a piece that was paid back before the booking, the player has paid for that piece and does not get it: solve it, or multi-quantity stays off at Google.

**From the attack on T-108:** `asOf` comes from each server's own clock: with clocks up to 60 s apart a newer word can wait until the nightly job. `AppleTransaction.ToPurchase` must return `Paid` with `PaidBack` on a partial refund.
