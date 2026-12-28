# The player's own money

Two places of the last tab, `SpendingLimit` and `Purchases` (`MoneyPlaces`). Neither is ever closed: whoever paid can look after it.

- **For a shop (T-114):** buy with `LimitStop.BuyAsync(Desk, flow, offer)`. What is above the own limit is told there, before the store opens, with the way to the limit. Every other end is news as before, and the shop tells it.
- **The limit** is US dollars by our list: `SpendingInfo`, and `PurchaseOfferInfo.UsCents` for what a pack counts. The price in the player's money comes from the store (`PurchaseFlow.PricesAsync`), or is not there.
- **What was spent** is `UsedCents - WaitingCents`.
- **My purchases** is `GetMyPurchases`, 20 at a time. Each state has its sentences in `OnePurchasePage`; each of them must be true in every case that leads to it.
- **Deliver again** is `PurchaseFlow.DeliverAgainAsync`, also the way to restore purchases for the reviewers of Apple.
- **Money back** opens the page of the store that took the money, not that of this phone. Addresses: `MoneyPlaces`.

See it: run the tests of this folder, then `node client/Assets/Game/UiKit/Preview~/preview.mjs shots [folder]`.
