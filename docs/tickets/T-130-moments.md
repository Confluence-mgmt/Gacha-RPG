## T-130 Things that happen by themselves

**User:** The tank calls a fallen friend back once; who gives everything helps even in the fall

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, `sim/Game.Sim/Flow/DeathStep.cs`, `sim/README.md` on the order of the steps, rulings R22, R39

**Borrows:** `ReviveHealth` and the steps of a tick

**Owns:** `sim/Game.Sim/Moments/`, `sim/Game.Sim/Flow/`, `sim/Game.Sim/State/`, `sim/Game.Sim.FromConfig/`, `config/schemas/skills.schema.json`, `config/README.md`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/Content.cs`, `shared/Game.Config/CombatRules.cs`, `tools/validator/`

**Stays out of:** `client/`, `server/`, the kits

**Blocked by:** T-129

**Done when:**
1. A passive may name one moment: an ally fell, I fell, I was hit; and `oncePerFight` → `MomentTests`
2. Two fall in one tick: the lowest slot is called back, always the same one → `MomentTests.TwoFallTogether`
3. The whole team falls in one tick, one of them calls back "when I fall": the fight goes on → `MomentTests.LastBreath`
4. Being hit pays once per action of the enemy, not per hit, and not for damage over time → `MomentTests.OncePerAction`
5. A Continue does not give "once" back; a new fight does → `MomentTests.Continue`
6. "Once" is part of the hash → `HashCoverageTests`

**Must-hold:** 1, 3
