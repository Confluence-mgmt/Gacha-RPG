## T-013 Damage, critical and elements

**User:** Hits feel fair and match the numbers shown

**Lane:** parallel

**Read:** This file is enough. The spec sections 6.5, 6.6, 4.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length

**Borrows:** The formula is given. No library

**Owns:** `sim/Game.Sim/Damage/` `sim/Game.Sim.Tests/Damage/`

**Stays out of:** the other module folders in `sim/`, which are built at the same time, and `Battle` itself (T-018). Work only against the seams in `sim/README.md`

**Blocked by:** T-002, T-003

**Done when:**
1. The three golden rows give 411, 477, 518 and the exact thousandths → `DamageTests.GoldenTable`
2. DEF 1,000 lets 83.33% through → `DamageTests.Defense`
3. Taken 30% with magic 20% gives x1.56, and dealt 30% with magic 20% gives x1.50 → `DamageTests.Buckets`
4. Critical ignores DEF, chance is kept between 0 and 100%, super critical only when granted → `DamageTests.Critical`
5. All 36 element pairs, using the element of the skill and not of the unit → `ElementTests.AllPairs`
6. The largest possible hit (Super Arts 180,000%, all bonuses) does not overflow `long` → `DamageTests.NoOverflow`
7. The result is never under 1 → `DamageTests.MinimumOne`

**Must-hold:** 3, 5

**Notes:** Ruling R29: "Arts damage up" covers Arts, True Arts and Super Arts; "critical damage up" also adds to a super critical (3.0 + bonus), behind a config value. Multiply in the printed order, divide by 10,000 after each step and round down. Another order gives other results and breaks replays.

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

##### 6.5 Damage formula

Sourced from the main Japanese GS wiki and checked against its own examples [GS].

```
A        = ATK after buffs = baseATK x (1 + sum of ATK up - ATK down)
attack   = A x 700 / (3500 + A)
D        = DEF after buffs x (1 - ignoreDEF)
defense  = 1 - D / (5000 + D)            critical hits: defense = 1
damage   = attack x defense
         x skillRate
         x (1 + sum of damage-dealt bonuses)
         x (1 + sum of damage-taken bonuses - sum of reductions)
         x critical x element x broken x content
result   = round down, minimum 1
```

**Buckets.** Bonuses inside a bucket add. Buckets multiply.

| Bucket | Contains |
|---|---|
| ATK | ATK up, ATK down |
| Damage dealt | Damage up, magic or physical damage up, element damage up, Arts damage up, killer bonuses [CHECK for killers] |
| Damage taken | Damage taken up, resistance down, bleed, minus mitigation and resistance up |

**Multipliers**

| Name | Value |
|---|---|
| Critical | x1.25 and ignores DEF [GS] |
| Super critical | x3.0 and ignores DEF [GS]. Only when an effect grants super critical |
| Critical damage up | Adds to the critical value: 1.25 + bonus [CHECK] |
| Element advantage, disadvantage, neutral | x1.2, x0.8, x1.0 [GS] |
| Broken target | x1.25 [GS]. One English source says 1.3. Config value |

Critical chance is the attacker's rate minus the target's critical resistance, kept between 0 and 100%. The element used is the **skill's** element, not the unit's [GS].

**Whole-number order.** Compute `attack` in thousandths, then apply each multiplier in the order printed, dividing by 10,000 after each and rounding down. Round to whole damage only at the end.

**Golden tests, no DEF, 100% rate**

| ATK | ATK up | attack in thousandths | Damage |
|---|---|---|---|
| 5000 | 0% | 411,764 | 411 |
| 5000 | 50% | 477,272 | 477 |
| 5000 | 100% | 518,518 | 518 |

DEF 1,000 must let 83.33% through. Damage taken up 30% with magic damage up 20% must give x1.56. Damage dealt up 30% with magic damage up 20% must give x1.50.

##### 6.6 Elements

Fire beats Earth. Earth beats Water. Water beats Fire. Light and Dark beat each other [GS, confirmed by several sources]. Neutral is neither strong nor weak, and only attacks and enemies can be Neutral.

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.
