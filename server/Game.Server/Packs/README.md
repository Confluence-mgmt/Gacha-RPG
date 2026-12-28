# The Monthly Card and the Starter Pack

Both are kinds of offers (`IOfferGoods`): bought, booked and refunded by `Purchases/` and `Refunds/` like any other. This folder keeps what they still have to give. Numbers: `config/money.json`. Calls: `shared/Game.Contracts/Packs`. All crystals of both count as bought.

## The card

10 crystals when it is booked, then 2 on each of 30 days of the game. The app calls `TakeCardDays` at every start and after a purchase: it gives everything that is ready, today with it.

- **A day belongs to one card at most.** The cards of a player run one after the other. `CardBook.CountTo` lets the days go by: each takes one day of the oldest card that has some left. `counted_to` says up to where, and never goes back.
- **Whatever changes the cards** (a purchase, a refund) counts to yesterday first, with the cards as they were. Today belongs to whoever takes the crystals next.
- The first day is that of the booking, or the one after it if the player took crystals of a card that day already. Days are never lost, they only move.
- `crystals` and `days` are copied at the purchase, so a new config changes no card that was bought.

| `kept` | What a refund does |
|---|---|
| 0 after all of the money | The card ends. The 10 and all days that were taken go back or are owed. The next card moves up |
| A share after a part of it | So many days are still paid for and still come. The share of the 10 goes, and of the taken days only those above `kept`. Both rounded for the player |
| All again when the refund is taken back | What was taken comes back, and the days that never came come from then on |

A refund that ends days or the ticket says so to the player: `Refunds/README.md`.

So `PlayerCards.RefundAsync` counts the share itself (`CountsTheShare`). With "a share of what was received" half a refund would end the card and take 28 days that are paid for.

## The Starter Pack

Once for each player, for ever, also after a refund: the unit stays, so a second one would be free. `StarterPacks.IsOneTooManyAsync` says so to `PurchaseStarts` (`purchases_only_once`, before the store is asked) and to `PurchaseDesk` (`WhyHeld.OnlyOnce`: Google gives the money back, Apple's is held with a critical line for support). Two pieces in one purchase are one too many too.

**Nothing in the ticket is chance.** The unit is chosen, and its first Luck is always the best that a summon can bring (`StarterPacks.Luck`). Whoever has a unit with every break gets tokens for one more. `TicketInfo.Luck` and `AsTokens` say both before the purchase and before the choice.

The ticket is the row in `starter_packs` and lies in no wallet and no box. `GetPacks` shows its units before the purchase. A refund of all of the money takes a ticket that was not used; a part does not, because one ticket has no parts.

## When the account goes

The two tables go with it, `purchase_payments` stays. The warning before it counts the days of cards that are left, also those that were not taken. It names an unused ticket too, and so does the card that chooses between two accounts (`PacksLeave`).
