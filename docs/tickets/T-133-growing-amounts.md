## T-133 Strength that grows

**User:** The less health Veska has left, the harder she hits

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, `sim/Game.Sim/Status/StatusModule.cs`, `sim/Game.Sim/Damage/DamageModule.cs`, spec 6.5, rulings R29, R37, R39

**Borrows:** The kinds of today, with one more field each

**Owns:** `sim/Game.Sim/Status/`, `sim/Game.Sim/Damage/`, `sim/Game.Sim/Gauge/`, `sim/Game.Sim/Flow/`, `sim/Game.Sim.FromConfig/`, `config/schemas/effects.schema.json`, `config/schemas/skills.schema.json`, `config/schemas/combat.schema.json`, `config/README.md`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/Content.cs`, `shared/Game.Config/CombatRules.cs`, `tools/validator/`

**Stays out of:** `client/`, `server/`, the kits

**Blocked by:** T-132, T-156, T-176

**Done when:**
1. An amount may grow in a straight line with missing health, with a highest value and the health at which it is reached → `GrowingTests.ByMissingHealth`
2. `stacks` may have `maxStacks`; one more renews the oldest → `BuffTests.MaxStacks`
3. A buff may hold for one action only (surely critical in this blow) → `GrowingTests.ThisActionOnly`
4. Healing by a share of the damage done, with a cap per action; damage swallowed by a barrier does not count → `HealTests.ByDamageDone`
5. Losing a share of health each second, never the last point → `StatusTests.DrainLeavesOne`
6. No overflow at the highest damage of all kits together → `DamageTests.Extremes`

**Must-hold:** 1, 3, 5
