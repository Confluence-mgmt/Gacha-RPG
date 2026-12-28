# Pulls that are paid with money

One pull or one multi pull, bought without crystals in between (spec 11.4, `docs/PURCHASES_AND_LINKING.md` 3.3 and 3.5). It is a purchase like any other (`Purchases/README.md`), and `DirectPulls` is what it gives.

1. The page of a banner says in `BannerInfo.Direct` what can be bought and what the worst case costs. The price in the player's money comes from the store.
2. `StartPurchase` carries the banner, its version and the player's number of pulls from that page, and is refused for the same things as a pull for crystals, and if the offer is not the very one on that page: name, number of pulls, worth and price. A row in `direct_pulls` keeps what was shown.
3. When the payment is booked, `SummonRoller` rolls in that same change: same dice, odds, counters, missions and record as for crystals. The result is kept as the app gets it.
4. The app asks `GetDirectPulls` after each such purchase and at every start, shows the result, and calls `SayDirectPullSeen`.

| When the money comes | What happens |
|---|---|
| The banner is as it was shown, and it was paid before the end | It is rolled. Also if we hear of it only after the end: the player paid in time |
| It was paid at the end or later; other chances; the banner is gone; the banner, all summoning or the game is switched off | The price in bought crystals and a mail that says so (`DirectPulls.Late`) |
| The player pulled on that counter meanwhile | The same. The guarantee on the page may be used up. A pull for crystals is refused for it too |
| Its end moved later, its price changed, or the offer sells another number of pulls by now | What was bought is rolled. The chances are the same (`DirectOffers.OddsOf`) |
| A hero joined the standard banner (ruling R83) | Paid before that day: rolled with the pool of then. Paid later: the chances are others, so the price |
| No start of ours: nobody was shown a banner | The price. Age and country were asked by `PurchaseDesk` |
| Several pieces at once | The first is rolled, the others come as their price: the page was for one |
| The same purchase again, from anywhere | The payment is found, and nothing is rolled. Behind it: one row for each start, which the database lets be rolled once |
| The money goes back | Everything stays, and the price **at the time of the start** is owed. If crystals came instead, those go |

## Whoever owes a pull

A debt takes only crystals, and a pull for money needs none. So "buy, pull, ask the money back" could go on for ever, with a debt that nobody pays. **While the price of a refunded pull is owed, no other pull can be begun directly** (`WhyNotNowAsync`, `purchases_owes_pull`). The page says so before the tap.

- Only a pull that was rolled and refunded, whose price was not there in crystals. A debt from a pack alone closes nothing.
- **By itself it only slows the loop**, for packs are open and pay the debt, and their money can go back too: 44 pulls in four rounds. What ends it is the pause for all buying after a number of refunds (`Refunds/README.md`, "The pause"). `RefundLoopTests` plays the attack: it ends in the second round, with 22 pulls made and the price of all of them owed. What was bought before the first refund is not stopped: see there.
- **A start from before the pause** that is paid during it comes as its price in crystals, also while its window may be open. What was paid before the pause is rolled.
- It is open again as soon as the player owed nothing at any moment since, or the refund was taken back. 5 crystals for one pull, 50 for eleven; by playing a player gets 200 to 240 a month, so one refund closes it for less than a day, or for about a week. Many add up: ten refunded multi pulls owe 500, which is more than two months. Of the packs only those that bring as much as is owed open it at once: for 50 that is the one of 56 and larger ones, or the one of 27 with its first doubling (54). The smaller ones, the card (10 at once) and the Starter Pack (30) pay a part.
- Money for a start from before the debt is booked. In the hour in which its window may be open it is rolled. Later its price comes in crystals and pays the debt, else a store of old starts would be the way round.

`CrystalsAsync` decides, and the number goes into `purchase_payments.crystals`. `GiveAsync` only reads it, so the two can never disagree.

**The worst case in dollars** is counted from nothing to the featured one, in the dearest mix of the offers: 79 single ones, and then a multi pull that is paid for whole.

**For later:** the notices of the stores (T-109) book without the app. Nothing is to do for that here.
