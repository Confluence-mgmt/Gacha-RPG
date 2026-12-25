## T-067 A battle uses everything the player has

**User:** My levels, breaks and items count in the fight, it costs energy and gives loot

**Lane:** serial

**Read:** This file, `server/README.md`, `server/Game.Server/Battles/README.md` and the README of each feature that plugs in. Rulings that apply:

- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R43, R47: Energy, and what comes back when a battle is given up

**Borrows:** nothing new

**Owns:** `server/Game.Server/Battles/` `server/Game.Server.Tests/Battles/` `sim/Game.Sim.FromConfig/` `sim/Game.Sim.Tests/FromConfig/`

**Stays out of:** `sim/Game.Sim/`, `config/`, `client/`, the rules of the other features: they stay in one place

**Blocked by:** T-045, T-047, T-052, T-055, T-058, T-060

**Done when:**
1. A real server starts a battle: `IUnitNumbers` comes from growth and `IItemNumbers` from equipment, and the numbers of a unit in the fight are those that the Growth and Equipment screens show → `BattleWiringTests.SameNumbersAsTheScreens`, for units and items in several states
2. Enhanced and broken items count with their strength and their shorter cooldown, not only their stats → `ConfigToSimTests.EnhancedItems`
3. The tier of a unit and the places of the party reach the sim → `ConfigToSimTests.TierAndPlaces`
4. A battle costs the energy of its stage and gives it back once when it is given up or ends differently on the server → `BattleWiringTests.EnergyOnce`, also with two phones at once
5. A finished battle reports to the missions, once → `BattleWiringTests.MissionsOnce`
6. The app builds the same fight from what the server sends: same `StartHash` → `BattleWiringTests.SameStart`
7. One won battle gives the drops (`StageLooter`, with `StageLoot` in key 5), the event currency (`EventEarnings.BeginAsync` with the energy, `WonAsync` with the win), the goals of the stage and the XP in one list and one change, each once, also with two phones and a repeat → `BattleWiringTests.EverythingOfOneWin`
8. A closed stage, an event that is over or an odds page that is missing refuses the start, and nothing was taken → `BattleWiringTests.RefusedStartCostsNothing`

**From T-052:** `PlayerUnit` has no field yet for the strength and cooldown of an enhanced item: levels and breaks change its stats, not its ability in the fight. `StartBattle` refuses until `IItemNumbers` is registered. Say in the config which stages use `EnergyUse.Story`. Key 5 of `FinishBattleReply` is kept for `StageLoot` (T-047).

**From T-052:** the tier of a unit goes into `PlayerUnit.Tier`, or a copy that is not awakened fights with everything.

**From T-058:** `StageWins` already reports `StageWon` and `BossWon` to the missions, once: line 5 is its test over the whole way, do not report again. Which stages are `EnergyUse.Story` says `ProgressContents.Of(config).UseOf(stage)`. Whoever calls `IPlayerEnergy.RankUpAsync` calls `IPlayerUnlocks.SettleAsync` after it.

**From T-063 part 2:** what a collection event earns while it is switched off must ask the switches (`Switches/`, ruling R52). Each new changing call needs `[Switch]`, and a new feature a line in `SwitchBoard.Features`.

**From T-058 (story):** the door refuses before `IStageCost` is asked. Free early energy is for `UseOf(stage) == StageUse.Story`. `StageWins` already reports StageWon and BossWon and pays the bonus goals: do not do it twice. A continue must reach `BonusGoalsFailed`.

**Must-hold:** 1, 4, 7

**Notes:** `StartBattle` fails on a real server until this is done (T-052). The seams are in `Battles/Seams.cs`. The gate for stages is of T-058, the drops of T-047, the events of T-060: connect them here, their rules stay with them. Continuing for crystals (spec 17.3) and deleting old battle rows are not built yet: propose how, build the second one if it is small.

**From T-048:** a payment of energy is deleted after `Game:RequestDays` (7 days), by the next fight of any kind that the player pays for. So a solo battle left open for longer may have no payment any more when the next start closes it. Then it is closed without giving back and the new one starts: `not_found` must never lock a player out of battles. Test: a battle open for 8 days, a room paid in between, then a new battle.
