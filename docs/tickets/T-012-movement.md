## T-012 Movement and reach

**User:** Units run, dash and shoot by themselves

**Lane:** parallel

**Read:** This file is enough. The spec sections 6.2, 4.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length

**Borrows:** none: rules are specific and small

**Owns:** `sim/Game.Sim/Movement/` `sim/Game.Sim.Tests/Movement/`

**Stays out of:** the other module folders in `sim/`, which are built at the same time, and `Battle` itself (T-018). Work only against the seams in `sim/README.md`

**Blocked by:** T-002, T-003

**Done when:**
1. Each of the 4 styles follows its rule, including `ranged` holding 8 to 12 units → `MovementTests.EachStyle`
2. Nearest enemy is picked, and a tie goes to the lowest slot → `TargetTests.NearestThenSlot`
3. `single`, `line`, `box` and `all` hit exactly what they cover, and an enemy on another row can be missed → `AreaTests.EachArea`
4. The row rule can be switched off in config → `AreaTests.DepthRuleIsConfig`
5. After a push a unit is back within 30 ticks → `MovementTests.RecoversInOneSecond`
6. Nobody leaves the 20 by 4 field in 500 (R35) random fights → `MovementTests.StaysInField`

**Must-hold:** 3, 5

**Notes:** A unit that is `Performing` stays in its action. `ReachMilli` 0 means the reach of its style. Positions are 1/1000 of a field unit. A square root, if needed, is a whole-number one.

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

##### 6.2 Movement and reach

- **The player never moves units** [GS]. Each unit follows its own movement style.
- The field is 20 units wide and 4 deep. Depth matters: an attack hits what its area covers, so an enemy on another row can be missed [CHECK].
- Styles: `melee` (walks to reach, returns), `dash` (jumps in, strikes, jumps out), `ranged` (holds 8 to 12 units away), `float` (ranged, ignores ground areas).
- Units pick the nearest enemy. If tied in distance, the lowest slot number.
- Attack area types: `single`, `line` (full width, 1 deep), `box` (width and depth given), `all`.
- Large bosses can push the party back. Units recover their position within 1 second.

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.
