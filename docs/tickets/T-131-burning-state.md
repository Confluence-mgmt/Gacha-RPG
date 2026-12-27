## T-131 The burning state

**User:** Kaeda's blade bursts out of its shell, and from then on she is another fighter

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, spec 6.3, 6.4, 6.9, rulings R6, R38

**Borrows:** Install and transformation states of fighting games: one visible state, one clock

**Owns:** `sim/Game.Sim/Stance/`, `sim/Game.Sim/Flow/`, `sim/Game.Sim/State/`, `sim/Game.Sim/Auto/`, `sim/Game.Sim.FromConfig/`, `config/schemas/effects.schema.json`, `config/schemas/skills.schema.json`, `config/schemas/combat.schema.json`, `config/README.md`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/Content.cs`, `shared/Game.Config/CombatRules.cs`, `tools/validator/`

**Stays out of:** the picture of the state (T-029, T-031), the kits

**Blocked by:** T-130, T-156

**Done when:**
1. An action can start a state with a time, and lift it to stage 2 without a new clock → `StanceTests.TwoStages`
2. An action can name another action that takes its place while the state runs, same button, same gauge → `StanceTests.OtherAction`
3. Effects and passives can ask for a stage → `StanceTests.OnlyInState`
4. It goes on through waves, pauses in no cut-in, ends when its unit falls → `StanceTests.WavesAndFall`
5. Auto lights it first and does not light it twice → `AutoTests.LightsOnce`
6. An event for its start, its stage and its end, so that the view can show it → `StanceTests.Events`
7. In 500 random fights the hash is the same on two runs → `RandomBattle`

**Must-hold:** 1, 3, 5

**Notes:** In the reference game the first use does no damage. If the playtest finds that dull, one config value gives it damage.
