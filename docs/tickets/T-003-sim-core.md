## T-003 Sim core: ticks, random, hash

**User:** The same battle always plays out the same way

**Lane:** parallel

**Read:** This file is enough. The spec sections 4.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length
- R7: Each ticket adds its own file in `scripts/check.d/`. Nobody edits `scripts/check.sh`

**Borrows:** The published PCG32 reference algorithm and its test values (pcg-random.org, Apache-2.0 or MIT). Microsoft BannedApiAnalyzers

**Owns:** `sim/` `scripts/check.d/30-sim.sh`

**Stays out of:** `shared/`, `server/`

**Blocked by:** none

**Done when:**
1. PCG32 matches the published reference values. Four separate streams come from the battle seed, and drawing from one never moves another → `RngTests.MatchesReference`
2. Same config, setup, seed and inputs give the same hash at every tick, 1,000 random battles → `DeterminismTests.SameInputSameHash`
3. One changed input or seed changes the hash → `DeterminismTests.DifferentInputDifferentHash`
4. `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets and `Dictionary` iteration break the build → `BannedApiTests.EachBannedUseFailsBuild`
5. The 12 steps of a tick run in the written order, proven with recording fakes → `TickOrderTests.RunsInSpecOrder`
6. Ties resolve by side, players first, then slot → `TickOrderTests.TieBreak`

**Must-hold:** 1, 3

**Notes:** You define the seams that T-012 to T-017 fill at the same time: state types, one interface for each of the 12 steps, the event types, and the config types the sim needs as plain read-only classes (it has no reference to `Game.Config`). Give each later module its own folder: `Movement`, `Damage`, `Gauge`, `Break`, `Status`, `Auto`. Write the seams in `sim/README.md`. Remove the placeholder test.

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

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.
