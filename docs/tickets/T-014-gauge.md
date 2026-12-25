## T-014 Gauge and yellow orbs

**User:** Building a team around generators pays off

**Lane:** parallel

**Read:** This file is enough. The spec sections 6.4, 4.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length

**Borrows:** none: rules are specific and small

**Owns:** `sim/Game.Sim/Gauge/` `sim/Game.Sim.Tests/Gauge/`

**Stays out of:** the other module folders in `sim/`, which are built at the same time, and `Battle` itself (T-018). Work only against the seams in `sim/README.md`

**Blocked by:** T-002, T-003

**Done when:**
1. Same category: the larger total gain wins, equal: the later wins. Different categories add. `Independent` always adds → `GaugeTests.CategoryRules`
2. No gain over time without a generator, and none from being hit → `GaugeTests.NoFreeGauge`
3. Maximum 100, 200 Awoken, 300 Ascended → `GaugeTests.Caps`
4. One orb for each 660% dealt, at most 5 for one action, 10 gauge to one random living ally, from the ether stream only → `EtherTests.OrbRules`
5. Broken enemies drop none, by a config switch → `EtherTests.BrokenSwitch`
6. `HP50` and `NoAilment` start and stop as health and status change → `GaugeTests.ConditionsFollowState`

**Must-hold:** 3, 5

**Notes:** Refreshing an effect that pays per second keeps its old start tick: a new start every 29 ticks would mean it never pays. Test this. Ruling R22: anything an effect pays per second uses the shared helper in sim/README.md, so 10 seconds pay exactly 10 times. Effects that last forever survive a fall and pause while down, all others end in `OnDeath`. "Total gain" is amount per second x remaining duration. Keep the losing effect: when the winner ends, it takes over again if it still runs.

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

##### 6.4 The Arts gauge

Sources, in order of importance:

1. **Gauge per second from generator units and passives.** This is the heart of team building. Good GS teams aim for about 8 to 10 per second from 2 or 3 generators [GS].
2. **Ether orbs.** Hits drop yellow orbs. Each gives 10 gauge to a random living ally [GS]. One orb per 660% of attack power dealt [GS, older measurement]. A single action drops at most 5 [OURS]. Broken enemies drop none [CHECK].
3. **Direct gifts** from skills, Arts and equipment.

The gauge does **not** fill by itself over time, and does not fill from being hit [GS]. The maximum is 100, 200 once Awoken, 300 once Ascended.

**Generator categories, which stop everything from stacking** [GS]

`A`, `B`, `Skill`, `HP50` (allies at or above half health), `NoAilment`, `Fire`, `Water`, `Earth`, `Light`, `Dark`, `Human`, `Beast`, `God`, `Independent`.

- Two effects in the same category do not add. The one with the larger total gain wins. If equal, the later one wins.
- Effects in different categories add.
- `Independent` effects always add, even two copies from the same kind of unit.

**Targets by stage of the game** [OURS]: new team 1 to 2 per second, end of story 3 to 4, raid-ready 6 to 8.

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.
