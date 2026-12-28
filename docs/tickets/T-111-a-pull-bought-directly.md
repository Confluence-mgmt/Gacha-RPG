## T-111 A pull bought directly with money

**User:** I can pay for one pull and see its price in my money, without crystals in between

**Lane:** parallel

**Read:** Spec 9, 11.4, 18.4; `docs/PURCHASES_AND_LINKING.md` 3.3, 3.5; `server/Game.Server/Summon/README.md`; T-105 and T-108

**Borrows:** The FTC's proposed order in the Genshin case: a direct price beside every random offer

**Owns:** `server/Game.Server/DirectPulls/`, `server/Game.Server.Tests/DirectPulls/`, `shared/Game.Contracts/DirectPulls/`, `server/Game.Server/Migrations/<number>_direct_pulls.sql`

**Stays out of:** odds, pity counters, how a pull is rolled: it calls the same code

**Blocked by:** T-105, T-108

**Done when:**
1. A paid direct buy rolls once on the banner that was shown, in the change that books it, with the same code, odds and counters as a pull for crystals → `DirectPullTests.SameRollerOnce`
2. A crash or a second message shows the same result again, never a second roll → `DirectPullTests.TwiceShowsTheSame`
3. Where paid random items are closed by age or country it cannot be started → `DirectPullTests.AsksTheGate`
4. If the banner is over or its odds changed before the money came, the player gets the price of the pull in paid crystals and a mail that says so → `DirectPullTests.LateMoneyNeverOtherOdds`
5. A result that was rolled while the app was closed waits and is shown at the next start → `DirectPullTests.ResultWaits`
6. A refund leaves the units and makes the price of the pull in crystals owed → `DirectPullTests.RefundOwesThePrice`
7. The call that shows a banner says the direct price and the worst case in pulls and in US dollars → `DirectPullTests.WorstCaseInMoney`

**Must-hold:** 1, 4, 5

**Notes:** Line 7 adds dollars to the pulls of spec 11.4, on the safe side until the lawyer answers. A few lines in `Summon/` to reach the roller and one field in the answer of the banner: list them in the report. Strict review (R11).

From the closing review of T-105: `StartPurchase` knows no banner and `CrystalsOf` cannot see whether it is over; both are needed here, and an offer that can refuse (T-110). This ticket may touch `Purchases/` for that. No existing row changes.

**From the review of T-108:** "{crystals} crystals were spent" is untrue for a pull bought with money: own words. Keep `AKindWithoutGoodsIsHeld` when the real pulls replace `TestPulls`.
