# What is bought with money

What a player paid for arrives exactly once. The calls: `shared/Game.Contracts/Purchases`. Why the key and the order are as they are: `docs/decisions/0105-purchases.md`. The prices and times: `config/money.json`. Whether anybody may buy: `config/regions.json`, today nobody.

1. `StartPurchase` asks age, country, a running deletion and the monthly limit (`PlayerSpending`), and gives a random id. The app hands it to the store with the purchase.
2. `DeliverPurchase` brings the proof. The server asks the store (`IStore.CheckAsync`), then `PurchaseDesk` books everything in one change: `purchase_payments`, `purchase_starts`, the monthly count, the goods, `purchase_closings`.
3. `ClosingJob` tells the store. It tries again after 1, 2, 4 ... 60 minutes until that works, for each store in a line of its own, so that a broken one delays no other. For whatever a store does not know of `closingAlarmHours` after the payment, tried or not, there is a critical line for that store each hour: somebody has to look, Google takes the purchase back after three days. A payment that claims to be from the future counts from now.

| The store says | What happens |
|---|---|
| Nothing: forged, another app | `purchases_not_good`, a line in the log, never why |
| Sandbox | The same, but for the accounts in `Purchases:Testers`. Apple's reviewers need one |
| Waiting | Nothing is given, the same pack cannot be started, the others can. It counts for the limit and holds up a deletion, again if the start was over |
| Declined, paid back | `NotPaid`, the limit is free |
| Paid, started with us | The player of the start gets it, whoever brings it and whatever changed since |
| Paid, without an id, or the second one with it, also for another pack | Age, country and a running deletion of whoever gets it decide, never the monthly limit. The country of the connection counts only if that player brings it. No: Google pays back and the app must not finish it, Apple's is held |
| Paid for an account that is gone | The same, and nothing is given |
| An id that we never gave, another product than the one started and not yet paid, a product or kind that nothing gives | Held, with a critical line |

**Held** is no end: the app must not finish it (`Finish` is false), and each delivery judges it anew. Google pays a held one back by itself after three days.

**A start that is not paid** ends after `startOpenMinutes`, one that waits after `waitingOpenHours` (`StartsJob`). That only frees the limit. The row stays, and money that comes later is booked all the same.

**What the numbers in the tables mean:** `PurchaseRows.cs`. They are stored, so never change one.

## For later

- **A store** (T-106, T-107): implement `IStore`, register it with `AddSingleton<IStore, ...>`. Throw whatever you like when it does not answer: that is "later". Return null only for what is no purchase of ours. `PaidAt` starts the clock of the alarm. Our id comes back as text: a text that is no id of ours is `Guid.Empty`, not null.
- **Another kind of offer** (T-110, T-111): implement `IOfferGoods`, register it with `AddScoped<IOfferGoods, ...>`. Until then it cannot be started.
- **Refunds** (T-108): `purchase_payments.crystals` is what was given with the doubling, `count_id` is the id for `PlayerSpending.RefundAsync`. A refunded one stays, so its size is not doubled again.
- **Notices** (T-109): the same `PurchaseDesk.BookAsync`, with the change of the player from `OwnerAsync`. A player who is gone can have no change of their own (`refuse_gone_player`), so a payment for one that comes without a phone needs a way of its own.
- **A page for what is held** does not exist. The critical line names the account and the reason.
