## T-145 Growth that lasts until the next step

**User:** Has something to grow in every week between the launch and the first big update, and uses what the raids give

**Lane:** serial

**Read:** This file, rulings R61, R82, R83, `docs/POWER_PLAN.md` parts 6 and 7, spec 7.3, 7.5 and 11, `tools/economy/README.md`, `tools/economy/open-findings.json`

**Borrows:** Shop lines with stock by week and month; Bond Stones

**Owns:** `config/growth.json`, `config/shop.json`, `config/drops.json`, `config/raids.json`, `config/README.md`, `tools/economy/`, `strings/text/shop.en.json`

**Stays out of:** crystals and their income, chances of banners, `server/`, `client/`

**Blocked by:** T-134, T-144, T-267

**Done when:**
1. Awakening costs the same as before; the ascend step keeps its price in the file and is closed → `EconomyTests.AscendIsClosed`
2. Raid cores buy Bond Stones and the best items by month, souls buy seeds and enhancing by week; no loop makes gold → `SellTests.NoGoldMine`, `EconomyTests.CoresHaveAUse`
3. The economy runs with ten heroes, cap 90 and the banner of T-144 open in a test copy: of what a free daily player got in month 3 at least a quarter is used, for gold, souls and cores → `EconomyTests.TheMiddleOfMonthThree`
4. The level cap of awakened heroes is 75 at launch and rises with each chapter (table in part 1 of the plan); a free daily player has four heroes at the cap between day 45 and day 90 → `EconomyTests.FourAtTheCap`
5. The middle free daily player has four fully awakened heroes (cap, 5 breaks, three 5-star items) not before day 150 and not after day 330: the gate of the first big update → `EconomyTests.TheGate`
6. The findings that are repaired leave `open-findings.json`; the report is written again → `tools/economy/REPORT.md`
7. Shards, prisms and heartstones have a use: every hero starts at 5 stars today, so the 15 shrine stages pay for steps nobody can take. Another drop or an exchange, and `EconomyCheck.cs` counts a step only if some hero can stand on it (tester Growth, find 1)

**Must-hold:** 2, 3, 4

**Notes:** Measured with today's income and a cap of 90: a free daily player has all five heroes awakened and at 90 on day 30, and then nothing grows for eleven months. XP, souls and stones come 20 to 100 times faster than they are used. If 3 cannot be met with shop lines alone, the drops of the Giant Boss go down before launch, never after it. The start values of 4 and 5 are guesses of the plan: the run decides, and the limit then goes into the test.
