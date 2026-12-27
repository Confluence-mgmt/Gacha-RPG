## T-128 Words for effects that the fight already knows

**User:** A tank strengthens the team's break, a healer heals second by second, a unit pays with its own health

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, `config/README.md`, `sim/README.md`, spec 6.5, 6.7, 6.8, rulings R20, R22, R33, R39

**Borrows:** The kinds of `sim/Game.Sim/Config/EffectConfig.cs` and the stats of `Enums.cs`, which exist and are tested

**Owns:** `config/schemas/effects.schema.json`, `config/schemas/skills.schema.json`, `config/schemas/combat.schema.json`, `config/combat.json`, `config/README.md`, `shared/Game.Config/Enums.cs`, `shared/Game.Config/Content.cs`, `shared/Game.Config/CombatRules.cs`, `sim/Game.Sim.FromConfig/`, `sim/Game.Sim/Break/`, `sim/Game.Sim/Config/Enums.cs`, `tools/validator/LinkCheck.cs` and the tests of these

**Stays out of:** `config/units.json`, `config/skills.json`, `config/effects.json`, `client/`, `server/`

**Blocked by:** T-143

**Done when:**
1. The config knows `revive`, `spend_health`, `cooldown_cut`, `taunt`, `break_damage`, `break_damage_up`, `healing_up`, and the target `other_allies`; each does in a fight from config what it does in the sim → `ConfigToSimTests.EveryKindArrives`
2. `resistance_up` and `resistance_down` can name `damageType` instead of `element`; both together are refused → `ConfigValidatorTests.ElementOrDamageType`
3. A heal with `durationMs` pays each second; a small share is allowed there, the span of `healBp` holds for heals at once → `ConfigToSimTests.HealEachSecond`
4. New stat "takes more break damage", used by the break module → `BreakTests.TargetTakesMore`
5. Break taken off as a share of the bar, once per fight and boss, another share for raid bosses; it never empties a bar → `BreakTests.ShareAtArrival`
6. `combat.actions.superArts` has a span for `breakValue` → `ConfigValidatorTests.SuperArtsBreak`
7. All fights of today give the same hash as before → `DeterminismTests`, the saved replays

**Must-hold:** 1, 3, 5
