# Privacy

The rules of spec 18.4 and ruling R46: age band, countries, the monthly limit, deleting an account. Pure rules, no database and no clock. Storage, the calls and the export are the second part of T-062. This is a build list, a lawyer looks at it before launch.

## Asking

`AccessTable` is the one place that says what is allowed. Ask in the same change that does the thing, at every use, and never keep the answer.

| Question | For |
|---|---|
| `Ask(feature, who, now)` | Linking, purchases, a name of one's own. For anything between two players it never says yes |
| `AskWith(feature, who, other, now)` | Friends, guild, co-op with strangers, chat signs: once for each other player |
| `AskPull(who, price, free, now)` | A pull for crystals |

- Then `answer.Allows(feature)`. Only the table can make an answer that says yes.
- A new feature gets a name in `Feature`. It is closed until the config has a row for it, and counts as between two players until it is named in `ForOneAlone`.
- The player who is refused because of the other one gets the same answer as for somebody who does not exist or who blocks. No answer, list or name may show who is a child, so everybody starts with a made-up name.

## Sample values, until the config has them

| What | Value |
|---|---|
| Bands begin at | 13, 16, 18. Above 120 is a typing mistake. The config may only be higher |
| Purchase | from 16 (R46). This one row opens it at 13 |
| Paid pull | from 16, never lower |
| All others | from 13, never lower |
| A country goes on counting | 3 days after the last sign of it |
| A higher monthly limit | after 7 days |
| Deletion | after 14 days, or at once |
| Extra time for an open payment | 3 days. Both together at most 28 days (GDPR 12(3): one month) |

## For the second part

- **Age.** `CorrectBySupport` is for the admin page only and is written down with who did it and why. What a phone or a store says goes through `JoinPhone`, and `Join` is only for two states from our own database: a phone could claim any correction number.
- **Deleting at once.** The call carries the way the player chose, with the warning of that way. If no payment is open, `Finish` follows in the same change. A linked player proves who they are again before "at once", since nothing leads back and the phone may be stolen. Apple allows such a step.
- **Deleting with a wait.** Tell all linked devices and addresses at once, with the way back.
- **A refund that arrives before its payment.** `Refund` says `UnknownPurchase`. Keep the notice and play it again after the payment has arrived, or the money stays counted and the crystals stay given.
- **The time of the server.** Refuse a time that is much further ahead than the last one that was saved, as `GameCalendar` asks: one wrong hour would delete accounts, raise limits and close a month.
- **Random content.** `SpendingBook.Start` is told by the shop config whether an item is random, never by the phone.
- **Purchases.** Look for the id in the table of purchases first, it is a unique key there.
- **Countries.** Two letters. Apple's Storefront gives three: translate them. A source that does not know gives null.
