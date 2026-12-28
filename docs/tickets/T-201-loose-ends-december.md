## T-201 Loose ends from the reviews of T-186 and T-199

**User:** A flood at one door never delays what I paid for, and no changed rule of a fight slips through

**Lane:** serial

**Read:** This file, `server/Game.Server/StoreNotices/README.md`, `sim/README.md`

**Borrows:** `AppleDoor` and `SimVersionTests`

**Owns:** `server/Game.Server/StoreNotices/`, `server/Game.Server.Tests/StoreNotices/`, `sim/Game.Sim.Tests/Core/`

**Stays out of:** the rules of the fight, purchases

**Blocked by:** T-183, T-186, T-199

**Done when:**
1. Each address of Apple's door has a limiter and a log counter of its own: junk at `/apple/logins` holds up no notice of a purchase → `AppleDoorTests.OneFloodOneDoor`
2. The README's setting `AppleAddress` says that the proxy passes both addresses on, with a limit for each caller
3. Noticed too: rounding at the 50% health border (500 of 1,001), a Continue after a loss by time that no longer heals the survivors, 1 health less there, skills ready one tick later at a wave → `SimVersionTests.EachRuleIsNoticed`
4. Noticed too in `FromConfig`: OnlyRevives, the awakened gauge, `contentBp`, the third item slot of the old Arena, the least speed of 1 a tick, by odd numbers and such rows in `SampleConfig.json` → `SimVersionTests.TheStartIsNoticed`

**Must-hold:** none

**Notes:** Cheapest while the version of the sim is still 1.
