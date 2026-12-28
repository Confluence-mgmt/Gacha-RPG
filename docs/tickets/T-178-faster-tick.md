## T-178 A tick costs a fifth less

**User:** Finished work is no longer stopped by chance, and the server has room for more fights at once

**Lane:** serial

**Read:** This file, `sim/Game.Sim.Tests/Battle/ReplayCostTests.cs`, `sim/README.md`, `docs/MUST-HOLD.md` 3

**Borrows:** What every game loop does: look a thing up once and not in every tick, ask the cheap question first, stop as soon as the answer is known

**Owns:** `sim/Game.Sim.Tests/Core/HashCoverageTests.cs`, `sim/Game.Sim/Auto/AutoModule.cs`, `sim/Game.Sim/Break/BreakModule.cs`, `sim/Game.Sim/Break/BreakTypes.cs`, `sim/Game.Sim/Core/RefList.cs`, `sim/Game.Sim/Core/StateHasher.cs`, `sim/Game.Sim/Flow/EnemyStep.cs`, `sim/Game.Sim/Flow/ItemClock.cs`, `sim/Game.Sim/Flow/TimerStep.cs`, `sim/Game.Sim/Gauge/GaugeModule.cs`, `sim/Game.Sim/Gauge/GaugeTypes.cs`, `sim/Game.Sim/Movement/MovementModule.cs`, `sim/Game.Sim/Movement/MovementTypes.cs`, `sim/Game.Sim/State/ActionState.cs`, `sim/Game.Sim/State/StatSheet.cs`, `sim/Game.Sim/State/UnitState.cs`, `sim/Game.Sim/Status/StatusModule.cs`, `sim/Game.Sim/Status/StatusTypes.cs`, `sim/README.md`, `sim/Game.Sim.Tests/Core/ShortWayTests.cs`, `sim/Game.Sim/State/ActionTable.cs`

**Stays out of:** the limit and the yardstick of `ReplayCostTests`, what any fight does, `config/`, `server/`, `client/`

**Blocked by:** T-133

**Done when:**
1. The long fight of `ReplayCostTests` costs at least 20 percent fewer numbers a tick than before, with bonuses that ask and without, limit unchanged → `ReplayCostTests.UnderBudget`
2. No new garbage → `ReplayCostTests.ATickLeavesNoGarbage`
3. Every fight stays what it was: same end hash and same events in at least 1,000 random fights and in all stages, before against after, and the recorded hashes in the tests untouched → `ArtsChainTests.OffChangesNothing`, `MomentTests.AFightWithoutMomentsKeepsItsNumber`
4. Each short way gives what the long way gave → `ShortWayTests`

**Must-hold:** 1, 3

**Notes:** On 28 December 2026 `UnderBudget(asks: True)` was red by chance, whenever GitHub gave a machine whose hasher needs 3.75 ns: 8,685 to 8,805 against 8,600. Other machines said 6,175 to 6,924. The limit is not raised, the test not repeated or skipped. If the yardstick makes that machine look worse, that is said with numbers and not changed.
