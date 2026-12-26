## T-020 Battle on screen, placeholder shapes

**User:** Sees the fight, smooth and readable

**Lane:** serial

**Read:** This file is enough. The spec sections 4.2, 4.3, 6.2, 6.9, 14.1 and the laws are copied below. Rulings that apply:

- R6: A solo cut-in is a pause of the display. The sim does not tick during it, so length and skipping never change a result or a replay
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity builds run in their own GitHub workflow, so the fast check stays under 5 minutes (19.1)

**Borrows:** Unity 2D sprites and the seams of T-006. Layout: `01_battle_gs_and_ours.png`

**Owns:** `client/Assets/Game/BattleView/` `client/Assets/Scenes/Battle.unity`

**Stays out of:** `client/Assets/Game/BattleOverlay/` (T-021), `client/Assets/Game/FramePlayer/` (T-028)

**Blocked by:** T-007, T-019, T-038

**Done when:**
1. Draws only from `Events` and state. No damage is computed here → `BattleViewTests.NoGameRules`
2. 60 frames blend between 30 ticks without a jump → `BattleViewTests.Interpolates`
3. The hash at the end equals the same battle run without a screen → `BattleViewTests.SameHashAsHeadless`
4. Portrait. Enemies left, party right facing left, by mirroring the view only: no sim file and no combat test changes → `BattleViewTests.MirrorsOnlyTheView`
5. The field as in the table of the fight in `docs/REFERENCE_TOUR.md` (R59): 1085 high on a canvas of 1080 x 1871, controls keep their distance from the bottom, the field takes what a taller phone has more. Depth rows in a ground band of about 420 px. Figures 180 to 220 px, a giant boss up to half the field's width → `BattleViewTests.FieldLayout`
6. 1x and 2x speed, pause, and pause on a phone call → `BattleViewTests.SpeedAndPause`
7. Loads in under 4 seconds and holds 60 frames on the reference phone → `device check, by hand`

**Must-hold:** 3

**Notes:** **R59 (new, wins over the layouts below):** Places, sizes, ways and times follow `docs/REFERENCE_TOUR.md` one to one. Our own pictures, frames, names. Look at the real screenshots first: `docs/REFERENCE_SCREENS.md` says where they are and what to see. Units are colored shapes in frames of the later art: about 260 px tall inside 384 x 384, boss 768, scaled to the sizes above. T-034 swaps them for sprites with no change in code.

**From T-018:** `client/ci/link_shared.py` does not bring `sim/Game.Sim.FromConfig` into Unity yet: add it, this ticket may change that one file.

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
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).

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

- The whole app is portrait, the battle too (add-on C1). Everything works with one thumb.
- Any two screens are at most 3 taps apart.
- A menu opens in under 300 ms. A battle loads in under 4 seconds.


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C1 | 14.1 | Battle is landscape | **Battle is portrait** [GS]. The whole app is locked to portrait |
| C2 | 6.1 | Players' units on the left, enemies on the right | **Enemies on the left, the party on the right, facing left** [GS]. This is a drawing change only. `Game.Sim` keeps its coordinates and the client mirrors the view. No combat test changes |
| C3 | 14.3 | Boss bar at the top of the screen | **Boss bar sits under the field, directly above the unit cards** [GS]. Layout in section 6 |

##### 6.1 Layout, on a 1080 x 2340 canvas

GS gives about half the screen to the fight and the lower half to the thumbs [GS]. We keep that.

| Area | From | To | Content |
|---|---|---|---|
| Field | 0 | 1190 | The fight. The background runs under the notch |
| Top strip, over the field | 140 | 220 | Loot count left. Speed and pause right. In co-op, connection state |
| Boss strip | 1190 | 1330 | Element, name, health with bars left, five orbs, Break bar. **Auto** sits at the right edge above it |
| Unit cards | 1340 | 1700 | Four cards, 249 wide, 12 apart |
| Equipment | 1710 | 2202 | 3 rows of 4. Each button 249 x 156. Each column belongs to the card above it |
| Safe area | 2210 | 2340 | Empty |

**Short phones, 1080 x 1920:** the field shrinks to 870. Cards and equipment keep their size. **Tablets:** the controls keep their width and sit centred, and the field fills the sides.

##### 6.2 The field

- Enemies left, party right, in a loose two by two group. The four depth rows of the field become a ground band about 420 px tall.
- A normal figure stands about 180 to 220 px tall on this canvas. GS figures measure about one sixth of the screen width [GS]. A giant boss fills up to half the field's width and may be cut by the edge, which makes it feel huge.
- The frames from spec 15.6 stay at 384 with a 260 px figure. That is slightly larger than needed, so they stay sharp.
- Backgrounds are quieter than characters: less contrast, softer edges, no pure white, no saturated color behind the party.
