# Purchases on the admin page

What support sees of the book of purchases (`Purchases/`, `Refunds/`), and the little that it can do. All money is our own price list in US dollars, never what the stores pay out, and the pages say so.

| Where | What |
|---|---|
| The page of a player | "Purchases", "Purchases without payment", "Refunds" (from `Refunds/`: what is not settled stands first), "Crystals owed" (from `Wallet/`), "Monthly limit" |
| `/Purchases` | Held purchases, refunds that are not settled, stores that were not told in time (the rule of the alarm: `ClosingJob.Late`), a purchase by its order number, questions of the stores that name no player, testers, the bought crystals of a day |
| `/Numbers` | Purchases, sales, tests: what was booked on the day. Paid back, waiting, owed: how it stood when the day was counted |

- **The store's key is shown nowhere**, not even hidden in a form or in a log. It is not among the columns that `SeenPurchases` reads. Forms and the log name `purchase_payments.id`, a random number of ours.
- **The number on a receipt is not the key.** Only the store knows which purchase it means, so it is asked: `IStore.FindOrderAsync`. Google's begin with `GPA.`, every other one goes to Apple. We store none of them.
- **Giving a held one** asks the store anew (`IStore.CheckKnownAsync`) and goes through `PurchaseDesk.BookAsync` like any delivery, in one change of the player with its line in the log. It goes only to the account that it is held for. Support overrules two reasons: a start that nobody knows, and another offer than the one started. **Age, country and a running deletion stay as they are**: the law decides those. What is refused stays held, and the button never pays money back.
- **The list of held ones** begins with the newest, 50 on a page. The address of the next page holds our own number of the last one.
- **Closing a held one** asks the store too, and works only when the store says that it is over, or does not know it any more. The log and `closed_why` say which (`store_over`, `store_forgot`), and so do the pages of support and of the player: a purchase that the store forgot is never called refunded. The row stays held and gets `closed_at`, so if the store calls it paid after all, the next delivery judges it anew and it is in the list again.
- **An account that is gone** is said in the list, whenever it went. There is nothing to give then.
- **Something broke on the way** (`held_broke`): nobody can know how far it came, so support is sent to the list, where it stands or not.
- **Buying is paused** (`Refunds/README.md`, "The pause"): who it is, until when, and one button that says that the refunds of a player so far do not count. It ends the pause at once and takes nothing off a debt.
- **Testers**: a row in `purchase_testers`, beside `Purchases:Testers` in the settings. What was given stays when the mark goes.
- **Bought crystals of a day** are added up from the ledger, of which no line can change. Once for the end of the day in UTC and once in Japan, which asks for 31 March and 30 September. In deleted accounts and in accounts that tested they are counted apart. Measured with 1 million players, 50,000 of them payers, and 4.8 million lines: 1 second. It goes by way of the wallet, because no migration may touch the ledger, not even with an index (`FeatureTests`).

## For a store

Both answer `CheckKnownAsync`: it is the question that the notices ask too (`IStore.LookAsync`), with the whole key. Both answer `FindOrderAsync`. That one has an answer in `IStore` that throws, so a store without it still books, and support reads "could not be asked just now".

| | `CheckKnownAsync` | `FindOrderAsync` |
|---|---|---|
| Apple | Get Transaction Info, as after a delivery | [Look Up Order ID](https://developer.apple.com/documentation/appstoreserverapi/look-up-order-id), several purchases possible, real ones only: the sandbox has no such question |
| Google | the same question as for a delivery: the token is the proof | [orders.get](https://developers.google.com/android-publisher/api-ref/rest/v3/orders/get), which names the token |
