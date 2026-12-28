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

**From the review of T-130 (PR 190, 28 December), first of all in this ticket:** 1. `EffectFlow.Reaches`: two units with `was_hit` and `revive` for one ally, hit in the same tick with one ally down, both spend their "once": without a named ally, skip whoever already has `ReviveHealth > 0`. 2. More than 64 moments on one unit pass the validator and then the fight throws: refuse in `SetupFromConfig` with a `ConfigToSimException`. 3. Tests for two breaks nobody noticed: standing up already in step 6 (`MomentFlow.Come`); `HitBy` keeping the number of an enemy from an earlier wave (`IsSomebodys` without `Present`). 4. `KitWords.cs`: the unit page must say "when an ally falls" and "once a fight" before T-134.
