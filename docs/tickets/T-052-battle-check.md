## T-052 Server checks every battle: the server half

**User:** Cheaters cannot invent a win

**Lane:** serial

**Read:** This file is enough. The spec sections 4.4, 4.3, 17.3, 18.2, 4.2 and the laws are copied below. Rulings that apply:

- R3: Unity 6000.3.31f1, .NET SDK 10.0.405, MagicOnion 7.12.0, LogicLooper 1.7.0, MasterMemory 4.0.0, Npgsql 11.0.0. A MagicOnion call was run on .NET 10 before choosing. No previews
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length
- R11: Strict review (`docs/STRICT-MODE.md`) apply to wallet, summon, purchase and account code from its first ticket

**Borrows:** none: `Game.Sim` runs on the server

**Owns:** `server/Game.Server/Battles/` `server/Game.Server.Tests/Battles/` `shared/Game.Contracts/Battles/` `server/Game.Server/Migrations/0009_*.sql` `server/Game.Server/Configs/` `server/Game.Server.Tests/Configs/ConfigArchiveTests.cs` `server/Game.Server/Game.Server.csproj` `server/Game.Server/Players/PlayerService.cs` `server/Game.Server.Tests/StateTests.cs`

**Stays out of:** `sim/`, `config/`, `client/`, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-018, T-043

**Done when:**
1. `StartBattle` returns seed and token, `FinishBattle` replays the inputs and answers only from its own result → `BattleApiTests.ServerReplays`
2. An edited input log, result, seed, team or config version is refused → `BattleApiTests.EditedResultRefused`
3. Finishing twice answers once → `RequestIdTests.RepeatReturnsFirstAnswer`
4. Resume within 10 minutes from the saved inputs, or give up → `BattleApiTests.ResumeWindow`
5. A battle is replayed with the config version it began with → `BattleApiTests.UsesOwnConfigVersion`
6. Rewards come through the one class of T-043, in the same change as the finish → `BattleApiTests.RewardsOnce`
7. `config_versions` keeps the content of each version, not only number and hash, so that a battle from an older config can be replayed after a restart → `BattleApiTests.OldConfigAfterRestart`
8. While two servers run different config versions, `GetConfigVersion` answers with the one this server runs, never with a newer one it does not know → `BattleApiTests.VersionIsTheOneThatRuns`

**Allowed:** one new file `BattleFingerprint.cs` in `sim/Game.Sim.FromConfig/` and one new test file for it; no change to files that are there.

**Allowed too:** the collection `Alone` for tests that take all threads, with its line above the class in `server/Game.Server.Tests/Matching/MatchRulesTests.cs`, and one line about it in `server/README.md`. `NobodyForgotten` stopped the thread pool for up to 7 seconds, so that a database test beside it could not open its connection in 15.

**Must-hold:** 3, 4

**Notes:** Read `server/README.md` first. Migration number: 0009. Drops come from T-047; until it is merged use its interface with a fixed table in the tests. A replay may not hold up the server: run it off the request threads, with a time limit. Rewards come in Phase 3: here `FinishBattle` stores the proven result. There is no energy yet, so "refund the energy" becomes a seam with a test name for Phase 4. Limit the length of the log and the work of a replay, so a huge log cannot stop the server.

**From T-044:** put `StatsOf` and the worn items into `PlayerUnit` of `Game.Sim.FromConfig`, and give the XP of a battle to the units; above level 90 that is the only way to XP. `GrowthTests.SameAsSim` builds its unit by hand until then. The end of an Arena fight goes through this check too (T-057).

**The config of a battle:** a battle is checked and ends with the config it began with, also after a restart of the server or a new config (T-058). `ServerConfig` keeps only the live one: store each config under its hash when the server loads it, keep the hash with the battle, and keep stored ones at least as long as a battle can be open. Rooms (T-050) and the Arena (T-057) use the same store.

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

##### 4.4 Who runs the battle

| Mode | Runs live on | Proven by |
|---|---|---|
| Story, farming, solo bosses | Phone | Phone sends seed id and input log. Server replays it, then grants |
| Arena | Phone | Same |
| Co-op raids | **Server** | Server is the battle. Phones send inputs and draw snapshots |

A replay must finish in under 300 ms of server time for a 3-minute battle.

##### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.

##### 17.3 Calls

| Area | Calls |
|---|---|
| Account | `Login`, `LinkAccount`, `SetAgeBand`, `ExportData`, `DeleteAccount` |
| Player | `GetState`, `GetConfigVersion` |
| Battle | `StartBattle` returns seed and token, `FinishBattle` takes inputs and returns rewards, `ContinueBattle` |
| Units | `LevelUp`, `Evolve`, `Awaken`, `Ascend`, `LimitBreak`, `Boost`, `Lock` |
| Equipment | `Equip`, `Enhance`, `LimitBreakItem`, `Craft` |
| Summon | `GetBanners`, `Pull`, `ClaimChoice` |
| Shop | `BuyWithCurrency`, `VerifyPurchase` |
| Social | `Friends*`, `Guild*`, `Report` |
| Arena | `ListOpponents`, `StartArena`, `FinishArena`, `SetDefense` |
| Misc | `ClaimMission`, `ClaimMail`, `EventShopBuy` |
| Live room | `Create`, `Join`, `Leave`, `SetUnit`, `Ready`, `Start`, `Input`, `Resync`, `Sticker` |

Every changing call takes `requestId`, runs in one database transaction, and returns the new state of what it changed.

##### 18.2 The eight tests

1. The same purchase sent twice gives crystals once.
2. A fake or altered purchase gives nothing.
3. A refund removes the crystals. The balance may go below zero, and then spending stops until it is repaid. Units are never deleted.
4. Two phones pulling at the same moment cannot spend the same crystals.
5. Changing the phone's clock changes nothing.
6. An edited battle result is refused.
7. One player can never read or change another player's data.
8. No keys or passwords in the repo or the app. A scan runs on every check.

##### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode only. No community bridge (add-on C8).

#### 23. Edge cases (each one becomes a test)

**Battle.** App killed mid-battle: offer to resume from the saved inputs within 10 minutes, or give up and refund the energy. Phone call: pause. Everyone dies on the same tick as the boss: the player wins. Two breaks in one tick: count one. Revive at the moment of wave change: allowed. Healing above maximum: ignored. Battle longer than 10 minutes: ends as a loss.
