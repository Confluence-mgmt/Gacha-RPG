## T-132 Faster items

**User:** With Halden in the team the item buttons light up again sooner

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, spec 6.3, 8, `sim/Game.Sim/Flow/ActionFlow.cs`, `client/Assets/Game/BattleOverlay/Logic/Readiness.cs`

**Borrows:** Cooldown recovery as speed, the usual form: 35% faster means 1.35 seconds pass in one

**Owns:** `sim/Game.Sim/Flow/`, `sim/Game.Sim/State/`, `sim/Game.Sim/Config/`, `sim/Game.Sim.FromConfig/`, `config/schemas/effects.schema.json`, `config/schemas/skills.schema.json`, `config/schemas/combat.schema.json`, `config/README.md`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/Content.cs`, `shared/Game.Config/CombatRules.cs`, `tools/validator/`, `client/Assets/Game/BattleOverlay/Logic/`

**Stays out of:** `server/`, the look of the buttons, the kits

**Blocked by:** T-131, T-098, T-156

**Done when:**
1. `equipment_speed_up`, for all items or one slot type, whole numbers, no drift over 10 minutes → `CooldownTests.Exact`
2. It works on what is running already and stops exactly with the buff → `CooldownTests.InTheMiddle`
3. At most 100% faster in sum, a config value → `CooldownTests.Cap`
4. "Items are ready again" for oneself, once per fight → `CooldownTests.OnceReady`
5. The ring on the button shows the true rest, also when the speed changes → `OverlayTests.RingFollowsSpeed`
6. The skill is not touched → `CooldownTests.SkillStays`

**Must-hold:** 1, 3, 5
