## T-129 Effects with a condition

**User:** Units have clever moments: "stronger against a Broken boss", "only while healthy"

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, `sim/README.md`, `sim/Game.Sim/Auto/AutoConditions.cs`, `sim/Game.Sim/Damage/DamageModule.cs`, rulings R22, R36, R39

**Borrows:** The conditions of auto play, so that one word means one thing in both places

**Owns:** `sim/Game.Sim/Conditions/`, `sim/Game.Sim/Auto/`, `sim/Game.Sim/Damage/`, `sim/Game.Sim/Status/`, `sim/Game.Sim/Flow/`, `sim/Game.Sim.FromConfig/`, `config/schemas/effects.schema.json`, `config/schemas/skills.schema.json`, `config/schemas/combat.schema.json`, `config/README.md`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/Content.cs`, `shared/Game.Config/CombatRules.cs`, `tools/validator/`

**Stays out of:** `client/`, `server/`, the kits

**Blocked by:** T-128, T-156

**Done when:**
1. An effect may carry one `when`: own health at least or under, no ailment on me, target Broken, target's health under, target has a status at least at a level, this action was critical, first use in this fight → one test for each in `ConditionTests`
2. A bonus against a target counts for that target only, also when one blow hits several → `ConditionTests.EachTargetAlone`
3. A lasting bonus with a condition on its owner switches in the same tick for all, whatever the order of the units → `ConditionTests.SameForEveryOrder`
4. Auto knows "target has a status at least at a level" and "own health at least" → `AutoTests.NewConditions`
5. No condition: no change of any hash → saved replays
6. The dearest tick stays under `limits.workPerTick` → `ReplayCostTests`

**Must-hold:** 1, 3, 5
