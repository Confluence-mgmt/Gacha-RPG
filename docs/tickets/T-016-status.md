## T-016 Status effects, buffs, barriers

**User:** Poison, freeze, shields and buffs do what they say

**Lane:** parallel

**Read:** This file is enough. The spec sections 6.8, 4.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length

**Borrows:** none: rules are specific and small

**Owns:** `sim/Game.Sim/Status/` `sim/Game.Sim.Tests/Status/`

**Stays out of:** the other module folders in `sim/`, which are built at the same time, and `Battle` itself (T-018). Work only against the seams in `sim/README.md`

**Blocked by:** T-002, T-003

**Done when:**
1. Each of the 10 effects does its thing for its default time → `StatusTests.EachEffect`
2. Chance to land is effect chance minus resistance, from the status stream → `StatusTests.LandChance`
3. A boss gains 50% resistance to the same stun for 20 seconds after it lands → `StatusTests.BossStunResist`
4. A buff that cannot stack is replaced by the newest → `BuffTests.NewestReplaces`
5. A barrier absorbs its total and the rest goes through. Cover moves a hit to the defender → `BarrierTests.AbsorbAndCover`
6. Healing above maximum is ignored, and Disease halves healing → `HealTests.CapAndDisease`

**Must-hold:** 3, 5

**Notes:** Refreshing an effect that pays per second keeps its old start tick: a new start every 29 ticks would mean it never pays. Test this. Ruling R22: anything an effect pays per second uses the shared helper in sim/README.md, so 10 seconds pay exactly 10 times. Effects that last forever survive a fall and pause while down, all others end in `OnDeath`. Before damage over time takes health, ask `IBreak.AllowsDamage` with no damage type: a puzzle boss may refuse it. Bleed adds to the "damage taken" bucket and lasts until cleansed. No unit resists Faint, but the boss rule above applies to it.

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

##### 6.8 Status effects

The effect kinds are [GS]. Durations and strengths are [OURS].

| Effect | What it does | Default |
|---|---|---|
| Poison | Damage each second | 1% of max health, 10 s. Bosses: 200% of caster attack |
| Burn | Damage each second | 150% of caster attack, 10 s |
| Paralysis | Cannot act | 5 s |
| Freeze | Cannot act | 5 s |
| Faint | Cannot act. No unit resists it | 4 s |
| Seal | Cannot use skills | 10 s |
| Curse | Cannot use equipment | 10 s |
| Blind | 30% of attacks miss | 10 s |
| Disease | Healing received halved | 15 s |
| Bleed | Takes 3%, 6% or 9% more damage at level 1, 2, 3 | Does not time out |

- Chance to land = effect chance minus target resistance.
- Bosses gain 50% resistance to the same stun for 20 seconds after it lands, so nobody can lock a boss forever [OURS].
- A buff states whether it can stack. If not, the newest replaces the old [GS].
- Barriers absorb a fixed total amount [GS]. Cover redirects an ally's hits to the defender [GS].

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.

#### 23. Edge cases (each one becomes a test)

**Battle.** App killed mid-battle: offer to resume from the saved inputs within 10 minutes, or give up and refund the energy. Phone call: pause. Everyone dies on the same tick as the boss: the player wins. Two breaks in one tick: count one. Revive at the moment of wave change: allowed. Healing above maximum: ignored. Battle longer than 10 minutes: ends as a loss.
