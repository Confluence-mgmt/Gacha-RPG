## T-108 A refund takes back what it gave

**User:** When money goes back, the crystals go back too, and nothing else is taken from me

**Lane:** serial

**Read:** `docs/PURCHASES_AND_LINKING.md` 3.3; T-104 and T-105; `PlayerSpending.RefundAsync`; spec 18.2 test 3

**Borrows:** Apple's fields for partial refunds; Google's advice for clawback

**Owns:** `server/Game.Server/Refunds/`, `server/Game.Server.Tests/Refunds/`, `server/Game.Server/Migrations/<number>_refunds.sql`

**Stays out of:** how a notice reaches us (T-109), the wallet itself

**Blocked by:** T-104, T-105

**Done when:**
1. A refund removes the crystals of that purchase with its doubling; spent ones are owed; no unit, item or gold is touched → `RefundTests.TakesCrystalsNeverUnits`
2. The same notice twice, or notice and nightly job together, takes once → `RefundTests.TwiceTakesOnce`
3. A notice that comes before the purchase is kept and applied right after the booking → `RefundTests.EarlyNoticeWaits`
4. A partial refund takes its share, rounded down; a second one adds up to at most the whole → `RefundTests.PartsAddUp`
5. A refund taken back restores exactly what was taken → `RefundTests.ReversalRestores`
6. The first purchase of a size stays used after a refund: no second doubling → `RefundTests.NoSecondDouble`
7. The monthly count follows; for a deleted account only the book changes → `RefundTests.LimitAndDeletedAccounts`
8. The player gets a mail that says what was taken and what is owed, in all languages → `RefundTests.ThePlayerIsTold`

**Must-hold:** 1, 4

**Notes:** Each kind of offer says itself what a refund takes; T-110 and T-111 use that. Strict review (R11).
