## T-015 Break and the boss gauge

**User:** Breaking the boss in time stops the big attack

**Lane:** parallel

**Read:** This file is enough. The spec sections 6.7, 4.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length

**Borrows:** none: rules are specific and small

**Owns:** `sim/Game.Sim/Break/` `sim/Game.Sim.Tests/Break/`

**Stays out of:** the other module folders in `sim/`, which are built at the same time, and `Battle` itself (T-018). Work only against the seams in `sim/README.md`

**Blocked by:** T-002, T-003

**Done when:**
1. At zero the boss is Broken for 300 ticks, cannot act, takes the broken bonus, then the bar refills → `BreakTests.BrokenTenSeconds`
2. One orb every 5 seconds, a 2 second warning, the big attack at 5 → `BossOrbTests.Cadence`
3. Break, Paralysis, Freeze or Faint cancel the cast and empty the orbs → `BossOrbTests.Cancel`
4. Two breaks in one tick count once → `BreakTests.TwoInOneTick`
5. Puzzle bosses: damage only while Broken, or only from one damage type → `BreakTests.Immunity`

**Must-hold:** 3, 5

**Notes:** Ask for stun state through the seam of T-003. T-016 builds the stuns at the same time.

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

##### 6.7 Break and the boss gauge

- Bosses have a **break bar** separate from health. Every action has its own break value: skills 600 to 1,800, Arts 1,000 to 3,000, True Arts 2,000 to 4,000, equipment 0 to 1,500 [GS].
- At zero the boss is **Broken for 10 seconds**, cannot act, and takes more damage. The bar then refills.
- Bosses also fill **5 orbs** over time. At 5 orbs they cast their big attack [GS]. Breaking the boss or hitting it with Paralysis, Freeze or Faint cancels the cast and empties the orbs.
- Base orb time is 5 seconds each. The big attack shows a 2-second warning.
- Some bosses take damage only while Broken, or only from one kind of damage. This is how bosses become puzzles.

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
