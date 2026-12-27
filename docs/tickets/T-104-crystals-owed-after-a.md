## T-104 Crystals owed after a refund

**User:** After a refund I see what I owe and why, I keep my units, and I can play on

**Lane:** serial

**Read:** `server/README.md` (wallet, lock order, migrations), `server/Game.Server/Wallet/`, spec 18.2 test 3, `docs/PURCHASES_AND_LINKING.md` 3.3

**Borrows:** Google's advice for clawback: a negative balance, and limits until it is repaid

**Owns:** `server/Game.Server/Wallet/`, `server/Game.Server.Tests/Wallet/`, `server/Game.Server/Migrations/0024_crystals_owed.sql`, `shared/Game.Contracts/Wallet/`

**Stays out of:** purchases, stores, `0002_wallet.sql`

**Blocked by:** none

**Done when:**
1. Taking back N crystals removes paid ones, then free ones, and the rest becomes owed, in one change → `CrystalsOwedTests.TakesPaidThenFreeThenOwes`
2. While crystals are owed the wallet has none; every new crystal from any source first pays the debt; what is left over arrives → `CrystalsOwedTests.EveryNewCrystalPaysFirst`, over all features that give crystals
3. Two phones, a refund and a pull at the same moment never lose or make a crystal → `CrystalsOwedTests.HoldsUnderARace`, many runs
4. Taking back can be undone exactly: the same numbers of paid, free and owed as if it had not happened, also when something was earned in between → `CrystalsOwedTests.UndoGivesBackExactly`
5. The nightly proof adds up with debts, and finds a debt that was changed by hand → `LedgerProofTests.CountsWhatIsOwed`
6. The wallet call says paid, free and owed; an old app that does not know the field still works → `CrystalsOwedTests.TheCallSaysIt`
7. Only the purchase code can make a debt → `CrystalsOwedTests.NobodyElseMayTakeBack`

**Must-hold:** 1, 4

**Notes:** Resolves the conflict between spec 18.2 test 3 and `CHECK (amount >= 0)` without touching a merged migration: the balance of the spec is the wallet minus what is owed. The new table has a history of its own that only grows, and is registered with `AddPlayerTables`. Strict review (R11). From T-117: `CrystalsOwed` on the card of the other account is always 0; its line in `AccountCards.ReadAsync` belongs to this ticket.
