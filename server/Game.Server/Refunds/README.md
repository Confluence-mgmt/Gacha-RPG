# When money goes back

What a refund takes: the crystals of that purchase with its doubling, bought ones first, then free ones. What is already spent is owed (`server/README.md`, "Crystals owed"). Units, items and gold always stay. The plan: `docs/PURCHASES_AND_LINKING.md` 3.3.

1. Somebody hears of a refund and calls `RefundJob.SayAsync`. That writes one row in `refunds`: **how much of this purchase is paid back now**. After that the caller can forget it.
2. `RefundJob` settles it, at once or as soon as the purchase is booked. `RefundDesk` works out the difference between what stands and what should, and takes or gives back only that, in one change of the player: crystals, `refund_parts`, monthly count, mail, and the note that it is done.

| The store says | What happens |
|---|---|
| The same again, from a notice, the nightly job or both | Nothing |
| A part, then a larger part | The rest up to the larger one, each time counted from the whole and rounded down. So the parts add up to the whole and never to more |
| A smaller part, or none: the refund was taken back | The newest parts are undone exactly (`UndoTakeBackAsync`), and what is then missing is taken anew |
| Something older than what we know | Nothing. Of two at the same moment always the same one counts |
| A refund of what is not booked, or held | It waits. If it is never booked, nothing was given and nothing happens |
| A part was paid back before the app brought the purchase (`StorePurchase.PaidBack`) | It is kept, the purchase is booked whole, and the share goes right after |
| A refund for an account that is gone | Only `refunds` says so |

- **Say the whole state, never only the newest part.** 30%, then 20% more, is `OfShare(…, 50_000, …)`.
- **A notice only makes you ask.** `asOf` is the moment at which the store was asked, taken before the question, and from `StoreMoments`: the clock of the database. By the clocks of the servers an old word of one that is ahead would count as newer. A notice can come late, or be signed anew with an old content.
- **Google's pieces:** `OfPiecesLeft`. The book always gives all that were bought, and the share of those that were paid back goes right after, also when that was before the booking (`StorePurchase.PiecesLeft`). So a piece comes back if Google takes its refund back.
- **Whoever asked a store about a whole purchase** calls `HearAsync`, which says it with `SayAsync` and answers whether that counts now. If not, another server began to ask later and was quicker: ask the store again.
- **The first purchase of a size stays used**: `purchase_payments.doubled` never changes.
- **One that fails** is tried again after 1, 2, 4 ... 60 minutes, and from the sixth time on the line is critical. The others go on.
- **Days of the card and the ticket** have a letter of their own (`Refunds.DaysGone`, `DaysBack`, `TicketGone`, `TicketBack`), because a small part of the money can take a day and no crystal. It says only what is new since the last word of the store: the days that do not come any more. Days that were taken go back as crystals.
- **The mail** has a gold coin in it (`Refunds:MailGold`), because the mailbox carries nothing without a thing, and its numbers in `MailInfo.Facts`: `crystals` (all that the refund is about), `moved` (of them out of the wallet or into it), `owed` (now, altogether). Each case has its own reason and text, so that none says that something went or came back which only changed the debt.

## For later

- **Another kind of offer** (T-110, T-111): `IOfferGoods.RefundAsync` says what a refund of all of it takes in crystals, ends what still runs, and says what that was (`RefundTakes`). It is asked again each time the store says something else, also when the refund was taken back (`Share.IsNone`). A kind that counts the share itself says `CountsTheShare`, as the Monthly Card does.
- **Refunds may start only when no old server runs any more**: `server/README.md`, "For the ticket that puts this online".
