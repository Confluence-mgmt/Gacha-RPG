## T-020 Battle on screen, placeholder shapes

**User:** Sees the fight, smooth and readable

**Lane:** serial

**Read:** This file is enough. The spec sections 4.2, 4.3, 6.2, 6.9, 14.1 and the laws are copied below. Rulings that apply:

- R6: A solo cut-in is a pause of the display. The sim does not tick during it, so length and skipping never change a result or a replay
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity 2D sprites and the seams of T-006

**Owns:** `client/Assets/Game/BattleView/` `client/Assets/Scenes/Battle.unity`

**Stays out of:** `client/Assets/Game/BattleOverlay/` (T-021), `client/Assets/Game/FramePlayer/` (T-028)

**Blocked by:** T-007, T-019

**Done when:**
1. Draws only from `Events` and state. No damage is computed here → `BattleViewTests.NoGameRules`
2. 60 frames blend between 30 ticks without a jump → `BattleViewTests.Interpolates`
3. The hash at the end equals the same battle run without a screen → `BattleViewTests.SameHashAsHeadless`
4. 1x and 2x speed, pause, and pause on a phone call → `BattleViewTests.SpeedAndPause`
5. Loads in under 4 seconds and holds 60 frames on the reference phone → `device check, by hand`

**Must-hold:** 3

**Notes:** Units are colored shapes with the size of the later art: about 260 px tall inside 384 x 384, boss 768. T-034 swaps them for sprites with no change in code.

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

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode first. Community bridges are a fallback.

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.

##### 6.2 Movement and reach

- **The player never moves units** [GS]. Each unit follows its own movement style.
- The field is 20 units wide and 4 deep. Depth matters: an attack hits what its area covers, so an enemy on another row can be missed [CHECK].
- Styles: `melee` (walks to reach, returns), `dash` (jumps in, strikes, jumps out), `ranged` (holds 8 to 12 units away), `float` (ranged, ignores ground areas).
- Units pick the nearest enemy. If tied in distance, the lowest slot number.
- Attack area types: `single`, `line` (full width, 1 deep), `box` (width and depth given), `all`.
- Large bosses can push the party back. Units recover their position within 1 second.

##### 6.9 Auto play

- Each unit has a setting for Skill, Arts and each equipment item: **On, Boss only, Off** [GS]. New units start on Boss only.
- **Rules list:** up to 5 "if this, do that" rules per unit at launch. GS allows 20. The top rule wins. Conditions: enemy Broken, orbs at least N, own health under X%, any ally under X%, own gauge at least N, wave number, enemy count.
- Speed is 1x or 2x in solo. Co-op is 1x.
- **Auto-advance:** a cleared story or farming stage can repeat or continue to the next by itself, with cutscenes skipped, until energy runs out or the team loses [GS].

##### 14.1 Look

New and ours. Clean and modern menus around rich characters. The style guide is written in Phase 1 and approved by the founder before menu work starts. It sets colors, type sizes, spacing, buttons, frames for each rarity, icons, motion speeds, and the battle overlay.

- Battle is landscape. Menus are portrait and work with one thumb.
- Any two screens are at most 3 taps apart.
- A menu opens in under 300 ms. A battle loads in under 4 seconds.
