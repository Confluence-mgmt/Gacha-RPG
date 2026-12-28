# What is bought with money

What a player paid for arrives exactly once. The calls: `shared/Game.Contracts/Purchases`. Why the key and the order are as they are: `docs/decisions/0105-purchases.md`. The prices and times: `config/money.json`. Whether anybody may buy: `config/regions.json`, today nobody.

1. `StartPurchase` asks age, country, a running deletion and the monthly limit (`PlayerSpending`), and gives a random id. The app hands it to the store with the purchase.
   When Apple's window closes with "pending", a parent still has to say yes, and there is nothing to deliver. The app then calls `SayPurchaseWaits` for its start. Only an open one of that player begins to wait, once. Google's waiting purchases are delivered like any other, and the store is asked.
2. `DeliverPurchase` brings the proof. The server asks the store (`IStore.CheckAsync`), then `PurchaseDesk` books everything in one change: `purchase_payments`, `purchase_starts`, the monthly count, the goods, `purchase_closings`.
3. `ClosingJob` tells the store. It tries again after 1, 2, 4 ... 60 minutes until that works, for each store in a line of its own, so that a broken one delays no other. For whatever a store does not know of `closingAlarmHours` after the payment, tried or not, there is a critical line for that store each hour: somebody has to look, Google takes the purchase back after three days. A payment that claims to be from the future counts from now.

| The store says | What happens |
|---|---|
| Nothing: forged, another app | `purchases_not_good`, a line in the log, never why |
| Sandbox | The same, but for the accounts in `Purchases:Testers` and those that the admin page marked (`purchase_testers`). Apple's reviewers need one |
| Waiting (Google) | Nothing is given. Its start waits: the same pack cannot be started, the others can, it counts for the limit with all its pieces and holds up a deletion, again if the start was over. That happens once for each start. Two that wait for one start count each by itself (`purchase_waits`), and the pack is free when neither waits. Without a start, for another product than its start, or after the time to wait it is not counted: nobody is known for it, or it had its time |
| Declined, paid back | `NotPaid`, the limit is free |
| Paid, started with us | The player of the start gets it, whoever brings it and whatever changed since |
| Paid, without an id, or the second one with it, also for another pack | Age, country and a running deletion of whoever gets it decide, never the monthly limit. The country of the connection counts only if that player brings it. No: Google pays back and the app must not finish it, Apple's is held. **Only because the age or the country is not known yet: held at both**, or a promo code that came before the question would be lost for good |
| The same while buying is paused after too many refunds (`Refunds/README.md`) | Google pays back. Apple's is held, and given when the pause is over |
| Paid for an account that is gone | The same, and nothing is given |
| Paid, and the player may have no more of it (the Starter Pack, once), whatever was started | Google pays back, Apple's is held with a critical line. Its start ends |
| An id that we never gave, another product than the one started and not yet paid, a product or kind that nothing gives | Held, with a critical line |

**Held** is no end, also when support has closed it (`closed_at`): the app must not finish it (`Finish` is false), and each delivery judges it anew. Google pays a held one back by itself after three days. `CatchUpJob` (`StoreNotices/`) has each one judged again a few times a day, so nobody has to open the app.

**Each start counts by itself.** An older one of the same pack goes on when a new one begins: its window may still be open, here or on another phone, and both can be paid. So under a limit with room for one there is only one, until the app says that the window was closed or its time is over. The app sends the same request again when it got no answer, so a lost answer counts once.

**A start that is not paid** ends after `startOpenMinutes`, one that waits after `waitingOpenHours` (`StartsJob`). That only frees the limit. The row stays, and money that comes later is booked all the same.

**A purchase of Apple that ends as `NotPaid` is never finished**, neither by the app nor by us. It was refunded, shared or restored. Apple can take a refund back, and one without our id would then reach us only through the app, which has it as long as it is not finished. It costs one question at each start of the app.

**A server without the settings of a store** tells that store nothing and takes no turn from the one that has them.

**A deleted account:** the rows of `purchase_starts` and `purchase_payments` stay for ever, without name and login. But `purchase_payments.key` is Apple's transaction id or Google's token, and the store can trace that to the person who paid. So they are not anonymous. Whether and how long we may keep them is a question in `docs/FOR_THE_LAWYER.md`.

**What the player reads** (`GetMyPurchases`, `MyPurchases.cs`): 20 at a time, the newest first. All payments of the player, with what `Refunds/` knows of each, and what was begun: while money can still come for it, and what waited and was not paid. A window that was closed is not among them. A start whose id came with a payment (`purchase_payments.named_start`) is that payment, also when it is held or goes back: one line and not two, unless another purchase still waits for the same start. The place of the next page is a moment and how many of that moment were shown, so what is bought meanwhile moves nothing. The number at the store never goes out.

**What the numbers in the tables mean:** `PurchaseRows.cs`. They are stored, so never change one.

## For later

- **A store** (T-106, T-107): implement `IStore`, register it with `AddSingleton<IStore, ...>`. Throw whatever you like when it does not answer: that is "later". Return null only for what is no purchase of ours. `PaidAt` starts the clock of the alarm. Our id comes back as text: a text that is no id of ours is `Guid.Empty`, not null.
- **Another kind of offer:** implement `IOfferGoods`, register it with `AddScoped<IOfferGoods, ...>`. Until then it cannot be started. `GiveAsync` gets the key of the payment and the start that it paid: write the key beside what was given, and a refund finds it. `RefundAsync` says what a refund takes. These may be left out: `IsOneTooManyAsync` is for what a player cannot have twice, `WhyNotNowAsync` for what cannot be begun at this moment. `MayStartAsync` refuses a start for what this one request says, before anything is written; `StartedAsync` keeps what the player was shown; `CrystalsAsync` is `CrystalsOf` for one payment, if it depends on more than the offer. The card and the starter pack: `Packs/README.md`. The direct pulls: `DirectPulls/README.md`.
- **Refunds**: `Refunds/README.md`. A refunded payment stays as it was booked, so its size is not doubled again.
- **Notices**: `StoreNotices/README.md`. They book with the same `PurchaseDesk.BookAsync`. A player who is gone can have no change of their own (`refuse_gone_player`), so for those there is `BookForGoneAsync`.
- **Support** sees what is held on the admin page and can give it: `PurchaseDesk/README.md`. For that each store also answers `CheckKnownAsync` and `FindOrderAsync`.
