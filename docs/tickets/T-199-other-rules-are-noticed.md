## T-199 Every changed rule of the fight is noticed

**User:** After an update no fight of mine is judged by other rules than those I played

**Lane:** serial

**Read:** This file, `sim/README.md` ("A new version of the sim"), `docs/tickets/T-074-old-app.md`, `server/Game.Server/Battles/README.md`

**Borrows:** `SimVersionTests` and `BattleFingerprint`

**Owns:** `sim/Game.Sim.Tests/Core/`, `server/Game.Server/Arena/ArenaJudge.cs`

**Stays out of:** the rules of the fight, `Game.Sim`, `Game.Sim.FromConfig`

**Blocked by:** T-074

**Done when:**
1. A changed rule of these turns the test red while the number stays: the time limit (also none at all), both teams falling in one tick, the most and the time border of the Arts Chain, the 50% health border of the gauge, zero defence → `SimVersionTests.EachRuleIsNoticed`
2. A change in `Game.Sim.FromConfig` alone (attack +1) turns it red: a fingerprint of the start over a fixed sample config, not the live one → `SimVersionTests.TheStartIsNoticed`
3. A fight that an update cut and that is ended afterwards is no error in the log of `ArenaJudge` → `ArenaJudgeTests.AnUpdateIsNoFault`

**Must-hold:** none

**Notes:** From both reviews of T-074: 23 of 30 changed rules and 0 of 5 changes in `FromConfig` were noticed. It is cheapest while the version is still 1. A forgotten number costs Arena players a loss. The other points stand in T-193 and T-009.
