## T-123 Google's test purchases: a real purchase and a real refund

**User:** Buying and refunding work on a real Android phone, not only against our stand-in

**Lane:** serial

**Read:** T-107, T-109, T-121; Google's pages on set-up and testing

**Borrows:** Google's licence testers, test cards and Play Billing Lab

**Owns:** `server/Game.Server.Tests/StoreGoogleReal/`, `docs/stores/google.md`

**Stays out of:** opening the shop for players

**Blocked by:** T-109, T-114, T-121, T-173, T-009, the founder's Google Play account with payments profile and Cloud project

**Done when:**
1. An app with the billing library is on the internal test track, and all products agree with `config/money.json` → `GoogleRealTests.ProductsAgree`
2. On a phone: approved, declined, slow card approved and declined, app killed after paying, promo code, purchase from outside the app; recorded with pictures → `GoogleRealTests.BookedPurchasesAgree`
3. The server consumes in time: no test purchase is given back by Google after three minutes → `GoogleRealTests.ConsumedInTime`
4. Refund, chargeback card and voided purchases arrive by notice and by job → `GoogleRealTests.RefundArrives`
5. What we keep of the country that Google reports agrees with Google's rule for it → `GoogleRealTests.CountryIsNotKept`
6. Every difference between our stand-in and Google becomes a case of the stand-in → `GoogleProofTests.LearnedFromTheRealStore`

**Must-hold:** 1, 2, 4

**Notes:** Test notices get a topic of their own. The service account gets only the rights it needs. Line 5: Google says that the country of its billing question must not be stored; our server keeps the country for three days, so either the source or the keeping changes, for the lawyer too. Strict review (R11).

**From the review of T-107:** if Google leaves out `refundableQuantity` instead of sending 0, an order already refunded without revoke still gives crystals. See what the real Google sends, or ask `orders.get`.
