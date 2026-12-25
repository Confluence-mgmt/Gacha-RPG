## T-017 Auto play rules

**User:** Lets the team fight by itself, their way

**Lane:** parallel

**Read:** This file is enough. The spec sections 6.9, 4.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length

**Borrows:** none: rules are specific and small

**Owns:** `sim/Game.Sim/Auto/` `sim/Game.Sim.Tests/Auto/`

**Stays out of:** the other module folders in `sim/`, which are built at the same time, and `Battle` itself (T-018). Work only against the seams in `sim/README.md`

**Blocked by:** T-002, T-003

**Done when:**
1. On, Boss only and Off for Skill, Arts and each item. New units start on Boss only → `AutoTests.Settings`
2. Up to 5 rules for each unit, the top matching rule wins, a sixth is refused → `AutoTests.TopRuleWins`
3. Each of the 7 conditions → `AutoTests.EachCondition`
4. An auto action is written to the input log like a tap, or is repeated exactly in a replay → `AutoTests.ReplayIsEqual`
5. `SetAuto` works in the middle of a fight → `AutoTests.SwitchLive`

**Must-hold:** 3, 5

**Notes:** Auto-advance between stages is not in this ticket (Phase 5).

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

##### 6.9 Auto play

- Each unit has a setting for Skill, Arts and each equipment item: **On, Boss only, Off** [GS]. New units start on Boss only.
- **Rules list:** up to 5 "if this, do that" rules per unit at launch. GS allows 20. The top rule wins. Conditions: enemy Broken, orbs at least N, own health under X%, any ally under X%, own gauge at least N, wave number, enemy count.
- Speed is 1x or 2x in solo. Co-op is 1x.
- **Auto-advance:** a cleared story or farming stage can repeat or continue to the next by itself, with cutscenes skipped, until energy runs out or the team loses [GS].

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.
