# Google Play, asked about purchases

The book in `Purchases/` decides who gets what. This folder only asks Google and tells it what became of a purchase, with Google's own client `Google.Apis.AndroidPublisher.v3`. Nothing here was ever tried against the real Google: that is T-123.

## What is asked

| Step | Calls | What counts |
|---|---|---|
| `CheckAsync` | `purchases.productsv2.getproductpurchasev2` with our package and the token | PURCHASED is paid, PENDING waits, CANCELLED is over. One product, at least one piece, and a time when it was paid |
| `CheckKnownAsync` | the same, for support | the token is the key |
| `FindOrderAsync` | `orders.get` with the number on a receipt, for support | The token in it. 404 and 400: there is no such order |
| `CloseAsync` | the same, then `purchases.products.consume` | Consumed already: done. Taken back already: done, with a line in the log |
| `GiveMoneyBackAsync` | the same, then `orders.get`, then `orders.refund` with `revoke=true` | Cancelled or refunded already: done. An order that names another token, or is on its way: later |

- **Everything that no page describes is "later"**: an unknown state, two products, no time, a page instead of an answer, a refusal with a reason that is not in `NoSuchToken`. Nothing is given or written down, and the app sends the token again.
- **A test purchase** (`testPurchaseContext` is there, whatever is in it) is the sandbox: it counts only for the accounts in `Purchases:Testers`.
- **Pieces that were paid back** (`refundableQuantity`) are `PiecesLeft`. The book gives all and `Refunds/` takes the share of those again, so a piece comes back if Google takes its refund back. None left is a purchase that was paid back.
- **No order number** (promo code, gift of Google's) is a good purchase. If it must be refused, nobody paid and there is nothing to refund: a line in the log, and Google takes it back after three days because nobody consumed it.
- **Before telling, it looks.** So a word that got lost does no harm, and no error text of Google's has to be understood.
- **Nothing is tried twice in here**, but for a pass that ran out. The app and `ClosingJob` try again, with their own pauses.
- **Errors carry only our words**, a status and a code word of letters: the client's own errors hold the address, and that holds the token.

## Settings

| Setting | What |
|---|---|
| `StoreGoogle__Package` | the name of the app at Google. Empty, with an empty key: this server has no Google, and `StartPurchase` says `StoreOff` |
| `StoreGoogle__Key` | the whole JSON file of the service account, from the secret store. Never in a file of ours |
| `StoreGoogle:Address` | a stand-in. Only with `ASPNETCORE_ENVIRONMENT=Development`, and only on `http://127.0.0.1` |

The server does not start with half of them, with a key that cannot be read, or with one that names another login address than Google's. The key is read at the start: a new one needs a restart.

## What has to be made in Google Play and Google Cloud (later, by the owner)

0. A developer account with a **payments profile**, and a build with the billing library on a **test track**: before that no product can be made.
1. A Google Cloud project in which the **Google Play Android Developer API** is switched on.
2. In that project a **service account** for this server alone, with no role in the Cloud project, and **one key of it as JSON**. It goes straight into the secret store. If it was ever seen anywhere else, delete it there and make a new one.
3. In the Play Console, "Users and permissions", invite the address of the service account **for this app only**, with two rights: **"View financial data"** (for all apps of an account the same right is called "View financial data, orders, and cancellation survey responses") and **"Manage orders and subscriptions"**. No other right. The list of voided purchases needs the first one.
4. Each product with exactly the id that stands under `google` in `config/money.json`. **Multi-quantity stays off.** No rental and no pre-order.
5. Licence testers for the accounts that test, and the numbers of their accounts in our game in `Purchases:Testers`: else a test purchase gives nothing. A test purchase that nobody consumes is paid back after three minutes.

6. The notices, with a topic and a subscription: `StoreNotices/README.md`.

## Sources, all read on 28 December 2026

- [productsv2](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2) and [getproductpurchasev2](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2/getproductpurchasev2): the fields. `purchaseCompletionTime` is when it became PURCHASED
- [products](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.products): "If not present, the quantity is 1"
- [products.consume](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.products/consume), [orders](https://developers.google.com/android-publisher/api-ref/rest/v3/orders), [orders.refund](https://developers.google.com/android-publisher/api-ref/rest/v3/orders/refund): both writing calls answer with an empty body
- [Fight fraud and abuse](https://developer.android.com/google/play/billing/security), [One-time purchase lifecycle](https://developer.android.com/google/play/billing/lifecycle/one-time), [Integrate](https://developer.android.com/google/play/billing/integrate): the token is the key, consume only after giving, refund and revoke what is refused, the three days begin with PURCHASED
- [Quotas](https://developers.google.com/android-publisher/quotas): 3,000 questions a minute for one-time purchases, and as many for orders. All together 200,000 calls a day
- [Getting started](https://developers.google.com/android-publisher/getting_started): service account and the two rights
- [Testing one-time products](https://developer.android.com/google/play/billing/test/one-time)

## Not on any page, to be seen in T-123

- **The refusals of Google.** The three in `NoSuchToken` are what its interface is known to say, not what it documents. `purchaseTokenNotFound` stands in an [issue at Google's own samples](https://github.com/googlesamples/android-play-publisher-api/issues/21). A wrong guess gives nobody anything: the app gets "later" instead of "not good".
- **How long somebody has to pay in cash.** The plan says 48 hours. Google says only "in the required timeframe", and [its page about cash](https://support.google.com/googleplay/answer/9462077) names no end. `waitingOpenHours` (72) only frees the limit; money that comes later is booked all the same.
- What `refundableQuantity` says after a refund without `revoke`, and for a promo code.
- Whether a purchase without an order has a `purchaseCompletionTime`. If it has none, it is never given and Google takes it back.
