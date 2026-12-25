## T-018 The whole battle

**User:** Wins or loses a full 3-wave fight

**Lane:** serial

**Read:** This file is enough. The spec sections 4.3, 6.1, 6.3 and the laws are copied below. Rulings that apply:

- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length
- R6: A solo cut-in is a pause of the display. The sim does not tick during it, so length and skipping never change a result or a replay

**Borrows:** none: joins T-012 to T-017

**Owns:** `sim/`

**Stays out of:** `server/`, `client/`, `config/`

**Blocked by:** T-012, T-013, T-014, T-015, T-016, T-017

**Done when:**
1. 4 against 3 waves with a boss runs from start to victory and to defeat → `BattleTests.FullFight`
2. Every action of 6.3 costs what it should, a wrong input is ignored and logged, never a crash → `BattleTests.InputRules`
3. Skills are full at every wave start → `BattleTests.SkillsReadyEachWave`
4. Continue heals all, and the bonus goals fail → `BattleTests.Continue`
5. Each battle edge case below → `BattleEdgeTests`
6. A 3-minute battle replays in under 300 ms on GitHub's machine, measured as work done for each tick, with the time printed → `ReplayCostTests.UnderBudget`
7. 1,000 random fights: no crash, same hash twice → `DeterminismTests.SameInputSameHash`
8. An effect that names an element or race reaches only those allies (R33) → `EffectTargetTests.OnlyElementOrRace`. `GaugeRules` is filled from `combat.gauge` and `combat.ether`, points x 1000, and two effects of one unit in one category have different ids → `BattleTests.GaugeFromConfig`
9. A hit whose plain product passes the 64-bit limit, but whose result fits, is still right: guards the split in `Times` → `DamageTests.NoOverflow`
10. While all its orbs are full a boss starts no other skill, so the big attack comes exactly 2 seconds after the warning. `BreakRules` is filled from `bosses.rules` with all four cancellers → `BattleTests.WarningIsKept`
11. Taunt changes the target of `Single` actions only (R22): `Flow/ActionStep.cs` picks again through `PickTarget` for every area today → `BattleTests.TauntOnlySingle`
12. A ranged unit 10 beyond its target, on the wrong side, ends 8 away, not 10 → `MovementTests.WrongSideNearestSpot`
13. `AutoRules` is filled from `combat.auto` (`MaxRulesPerUnit`, `NewUnitMode`), `AutoSetting` becomes `AutoMode` by name, not by number, and `sim/README.md` says how rules, settings and targets of auto work → `BattleTests.AutoFromConfig`
14. `StatusRules` is filled from `status.json` (`durationMs` null = `Forever`), and the comment in `EffectConfig` says that an ailment does not read `RateBp` → `BattleTests.StatusFromConfig`
15. `AutoRules.NewUnitArts` comes from `combat.auto.newUnitArts` (ruling R38) and the growing boss stun resistance from `status.json` (R40); if the key is missing, this ticket adds this one key to `config/`, its schema and its type in `shared/Game.Config/`, the only exception to "Stays out of" → `ConfigToSimTests.AutoArtsAndBossStun`
16. Auto on a chosen Arts that the unit does not have and nothing lower: it takes the next higher one, so that a unit without a plain Arts never stands still → `AutoTests.NothingLower`
17. Of two equal effects or barriers in one group the newer one counts and the other waits, never both waiting (`StatusModule.cs`, nobody notices a break today) → `StatusTests.EqualValues`

**Must-hold:** 1, 3, 5

**Notes:** Small tests left from the review of T-003: lowest health by share, `SpendHealth` leaves 1 health, a revive is capped at the maximum, `SourceMaxHealth`, `CooldownCut` leaves a Forever cooldown alone. From the design add-on (C4): an equipment input may name an ally. For `Equip1` to `Equip3` with an effect on one ally, `targetSlot` is the slot of that ally; with no choice the rule of the item decides. A wrong or fallen target is refused like any wrong input. `Flow/InputStep.cs` looks only among enemies today. Test: `BattleTests.ItemOnChosenAlly`. Config has no key for the moment of an action's own effects: they land with its first hit, or, without hits, halfway through the action. Phone call, resume after 10 minutes and the energy refund belong to the app and server (T-021, T-022). Here only: same-tick death, two breaks, revive at wave change, healing, the 10 minute limit. From T-012: fill `SpeedMilli` by style (200 a tick, dash 800; at 0 a unit never moves) and `PushRecoverTicks` from `pushRecoverMs`. Units are points today: give each a body half-width (0 when not set) and measure reach to the edge of the target, so melee does not stand inside a giant boss. Test: `BattleTests.MeleeStopsAtBossEdge`.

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

##### 6.1 Shape

- Real time, side view. On screen: enemies on the left, the party on the right, facing left [GS] (add-on C2). The sim keeps its own coordinates, the client mirrors the view.
- **4 units, all yours.** There is no borrowed fifth unit [GS].
- Usually 3 waves, with the boss in the last [GS]. Config allows 1 to 5.
- Skills are fully charged at the start of every wave [GS].
- Defeat offers Continue: 5 crystals, full heal, price never rises. Continuing fails the stage's bonus goals.

##### 6.3 What a unit can do

| Action | Cost | Input | Typical power |
|---|---|---|---|
| Basic attack | None | Automatic | 100% |
| Skill | Cooldown, 10 to 18 s | Tap | 1,800 to 3,500% [GS] |
| Arts | 100 gauge | Swipe up | 15,000 to 30,000% [GS] |
| True Arts, Awoken units | 200 gauge | Swipe up twice | 30,000 to 100,000% [GS] |
| Super Arts, Ascended units | 300 gauge | Swipe up three times | 100,000 to 180,000% [OURS] |
| Equipment 1 to 3 | Own cooldown, 20 to 60 s | Tap the item, or drag it onto the column of an ally. Hold to read it (add-on C4) | Varies |

- Using a skill cancels the unit's basic attack in progress.
- Arts play a cut-in of 0.8 s. True Arts 1.2 s. Super Arts 2.0 s. In solo play the battle pauses for the cut-in. In co-op it does not pause, and only the caster sees the full cut-in.
- Cut-ins can be shortened or turned off in settings.

#### 23. Edge cases (each one becomes a test)

**Battle.** App killed mid-battle: offer to resume from the saved inputs within 10 minutes, or give up and refund the energy. Phone call: pause. Everyone dies on the same tick as the boss: the player wins. Two breaks in one tick: count one. Revive at the moment of wave change: allowed. Healing above maximum: ignored. Battle longer than 10 minutes: ends as a loss.


---

# Copied from docs/DESIGN_ADDON.md, version 1.1

It wins over the spec text above in the eight points of its section 1. Pictures named here are in `docs/design-reference/`: position, size, order and time only, never their look.

#### 1. Corrections to the spec that apply here

| # | Spec section | The spec says | Correct version |
|---|---|---|---|
| C2 | 6.1 | Players' units on the left, enemies on the right | **Enemies on the left, the party on the right, facing left** [GS]. This is a drawing change only. `Game.Sim` keeps its coordinates and the client mirrors the view. No combat test changes |
| C4 | 6.3 | Tap an equipment item to use it | Tap still works. Also **drag an item onto an ally's column to choose who gets it, and hold an item to read what it does** [GS]. In solo, the fight pauses while the text is open. A quick drag does not pause it. Co-op never pauses. The existing `targetSlot` input carries the choice |
