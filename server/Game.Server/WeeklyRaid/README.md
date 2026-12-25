# Weekly Raid

Spec 13.3 and 13.4. One boss from Monday 04:00 UTC to the next Monday, five levels, as many tries as a player wants. **Only the rules are here so far.** Nothing calls them: contract, tables and service are the second part, below.

| Class | Is |
|---|---|
| `RaidBook` | The rules: which raid it is, who may begin, what somebody gets. No clock, no database, no dice of its own |
| `RaidTerms` | Every number, and `Check`, which finds terms that make no sense. The one place to change with T-055 |
| `RaidSetup` | Puts the rules of the week into a battle, as data for `Game.Sim` |
| `RaidState`, `RaidEntry` | What is saved: a player's week, and a player's fight |

## What holds

- **Week.** The list in the config says which boss comes in which week. The time decides, so the change needs no start of the server. A new order is a new line that begins in a coming week, so it never changes the week that is running. A fight keeps the week in which it began (`RaidEntry.Week`): `End` takes the state of that week and refuses any other.
- **Rewards.** Gold and materials with every win. Cores, stones, crystals and the frame only with the first three wins of a week, whatever the level. The crystals stop at seven for the week, and three full wins of any level, also the first, are enough for them. The frame comes once for ever.
- **Rules of a boss.** Three, by name. A line of the weeks can name three others for the same boss. A rule is a list of changes to stats, for the boss or for the whole team, that last for the fight. The sim plays them as passives. `Check` keeps a week winnable: each change has a limit, and what the rules of a week take off one hit together, or off the attack of the team, has one too.
- **Gate.** The table of the unlocks (`Progress/UnlockBook`) decides, with its row in the config: rank and an awakened unit. Everybody in the room needs it, guests too. As everywhere, what was open once stays open.
- **Guild.** A win counts for the guild in which the player was when the fight began, after the three full wins too.

| 13.4 | Rewards here |
|---|---|
| Lost connection | As if nothing had happened. So the rules are not even told. Whoever never tapped is the row "no input" |
| Left on purpose | Nothing, no full win is used up, no win for the guild |
| Host leaves | Nothing is different for the others |
| No input at all | In full while there were fewer than three such wins on that day, in any room. Then half: gold and crystals cut and rounded down, each other thing stays with the chance of one half (R50). No win for the guild |
| Server restarts, or the fight is lost | Nothing, and nothing is used up |

## Decisions

The first five are ruling R55. The others are our own choice.

- **A halved win uses up one of the three.** Else somebody who never plays would get half of the cores again and again, without an end.
- **It does not count for the guild.** Crystals are halved like gold, and only those that were given count for the seven.
- **The frame belongs to the full rewards.** Whoever wins level 5 for the first time as the fourth win of a week gets it with the first full win of level 5 in a later week.
- **The seven crystals can be reached at every level.** So each level gives at least three with a full win.
- **All rules of the boss of the week are active together.**
- **The fight counts for the week in which it began.** The spec has the same for events (section 23).
- **The drops of the stage come on top, by the room, with every win** (`StageLooter`). So `Check` refuses a raid whose stage drops anything but gold and materials, or something that another level gives as a full reward.
- **Two rooms that end together:** the rules count one after the other. That nobody reads the same state twice is the lock of the player, in the second part.

**From elsewhere (R19):** fighting on without the full reward until the week turns is the known "loot lockout" of raids: the boss can be beaten any number of times, the loot comes only so often until the reset (Blizzard Support, us.support.blizzard.com/en/help/article/269958; read as a search result, it speaks of one time and not of three). The numbers are those of the spec. Everything else is made of what the project has: `GameCalendar`, `RoomRules`, `UnlockBook`, `DropTable`. For the list of the weeks nothing was looked up.

## What the config has to say (T-055)

Until all of it is there, `RaidTerms.From` gives no terms and the names of what is missing, and every question is answered with `Closed`.

| Missing | Where |
|---|---|
| Bosses with their levels in order, and for each level a row with a stage | `raids.json` |
| `levelsPerBoss` (5), `rulesPerBoss` (3) | `raids.json` |
| Each level: gold and materials for every win | `raids.json` |
| Each level: cores, stones and crystals (at least 3) for a full win, no gold there. The last one: its frame | `raids.json` |
| `fullWinsPerWeek` (3), `crystalsPerWeek` (7) | `raids.json` |
| The rules: a name and effects for the boss and for the team. Rows of `effects.json` fit, each with a group of its own (`stackGroup` = its number) | `raids.json` |
| `mostRiseBp`, `mostCutBp`: the most that one change adds, and the most that the rules of a week take away. Proposed: 10000 and 5000 | `raids.json` |
| The weeks: from which one on, the bosses one after the other, other rules for one of them | `raids.json` |
| The row of the unlocks: rank 20 and an awakened unit | the table of T-058, `ProgressTerms.Unlocks` |

The items `raid_core` and `break_stone` (`GrowthTerms`) and `gold` have to be known. Four values have a home and get no second one: the beginning of day and week (`DailyRules`), the three idle wins in full and the half (`RoomRules`, `RoomTerms.From` of T-050), the chance of a halved drop (`DropTerms.HalvedKeepsBp`).

The phone needs the rules too, with the same code, or its fight has another start hash. So with the config `RaidSetup` moves to `sim/Game.Sim.FromConfig`, which also makes the effects out of the rows. That folder belongs to T-055.

# The second part

## What the raid room (T-050) has to hand over

As of commit 0717de0 a room gives nobody the chance to say anything about a raid. It needs one seam, for example `IRoomRaids`, with an empty one of its own. This feature registers the real one with `AddScoped`.

| When | What the seam gets | What it can say | Why |
|---|---|---|---|
| Room opened, boss chosen, somebody sits down | Raid, player, a command for the connection | A code | A guest needs the unlock too. Boss of another week, or closed |
| `RoomStarter.StartAsync`, before `Replay.Begin` | `FightOrder` | A code, who has to go, or the rules of the week | Again, because hours can lie between. "Again" goes over Monday. **`RaidBook.Begin` is called here, once, at one moment** |
| Between `Replay.Begin` and `new RaidFight` | The `BattleSetup` | Another `BattleSetup` | `RaidSetup.With`. `Beginning.Fingerprint` must be taken after it |
| `RoomFightInfo`, a new key at the end | | The names of the rules | The phone builds the same fight |
| In the change `Rooms.Start`, first of all | `Change`, `FightOrder`, the `RaidBegin` from above, also for the retry | A refusal | Exactly what the fight is played with is written down in the same change that takes the energy, or not at all. Asked a second time at 04:00, the same boss can have other rules: played with the old ones, saved for the new week |
| In the change `Rooms.Win`, before `RoomStore.PaidAsync` | `Change`, `IChangeRequest`, fight, raid, the config of the fight, `Acted`, how many idle wins were before it that day | What to put into the answer | The reward, once, together with "paid" |
| `RoomReward`, a new key at the end | | Full or not, halved or not, received, frame, wins and crystals of the week | The result screen, also for a phone that was away. `RoomReward` is saved as it is |

Whoever left, and every player of a lost or cancelled fight, needs no call: they get nothing here. A lost connection must not be reported as `Left`; it is not today.

**For the screens:**

- The room says before "ready" how many full wins each player has left **for themselves**, so nobody spends one by accident. The others do not see it.
- The result says why a reward was halved, and that one tap in the fight prevents it.
- The three idle wins of a day are those of all rooms: idle Giant Boss wins use them up too. The text must not promise three for the raid.

**Three things that stand in the way whoever builds this:**

1. **`IStageGate` refuses every raid.** `RoomStarter` asks it for the stage. `Progress/StageEntry` answers `not_found` for each stage that a row of `raids.json` names (`StageUse.Raid`), and a room can only be opened with such a row. The tests of the rooms do not see it, because `TestGate` stands there. For a raid of this feature the room must ask the seam instead. For all others the gate needs a line of its own.
2. **Switches do not reach a room** (T-063). They are asked in `PlayerServiceBase.ChangeAsync`; a room begins with `RunForJobAsync`. So the start of a room must ask `SwitchStore.OffAsync` itself, or maintenance and "raid off" change nothing. The end must not ask: what is running finishes.
3. **A raid that nobody claims is open to everybody in every week.** While this feature is closed its raids must be closed too, so the seam also answers for raids that it knows only as `weekly_raid` (the kind of the enemy).

## Contract

`IWeeklyRaidService.GetWeek`, a read: the raid of the week with rules, levels, rewards and end, the player's full wins that are left, wins and crystals of the week, the frames, and why it is closed for this player (`IPlayerUnlocks.WhyClosedAsync`), in the form of R51. Nothing else: a fight is begun and ended by the room. Codes in `WeeklyRaidErrorCodes`: closed, no raid now, another week. Locked is `progress_feature_locked`.

- **`[Asks]`:** `[AsksNobody("only the player's own week")]` on the service. Who may be together in a room is asked by the room, the guild by `PlayerGuild`.
- **Switch:** "weekly_raid" in `SwitchBoard.Features`. A read has none. The start of the room asks for it (above).

## Tables, `0014_weekly_raid.sql`

| Table | Key | Columns |
|---|---|---|
| `weekly_raid_weeks` | player, week | wins, crystals. Checks: not below 0. A trigger: never down |
| `weekly_raid_fights` | fight, player | week, raid, rules, begun_at, settled_at. A trigger: the start is fixed, `settled_at` is written once |
| `weekly_raid_frames` | player, frame | got_at. The key makes it once for ever |

No foreign key to `room_fights` (0008): T-050 deletes its rows after `KeepDays`. No guild here: `guild_wins` (0018) has it, and two places could differ. So the second part takes `Guild` out of `RaidSeat` and `RaidEntry`, and `CountsFor` becomes yes or no.

**Clean-up of `weekly_raid_fights`** by age, for living players too: older than `Rooms:KeepDays`, by a declared `[WritingJob]`. The trigger on DELETE lets go what is old enough, and everything of a player without a row in `logins`. **Never an entry whose player the room still owes something** (`room_fighters.state` 'fighting' or 'owed'), however old: `RoomJob.DeleteOldAsync` keeps those rows too, and without the entry nobody could say what to give. An entry that was never settled because its fight was lost, cancelled or left goes by age. `weekly_raid_weeks` and `weekly_raid_frames` stay for as long as the account, their trigger asks `logins` only.

## Locks

1. Start: the change of the host. `IPlayerUnlocks.NeedAsync` for the host, the rows of all players in `weekly_raid_fights`, then `PlayerGuild.BeginAsync(change, fight, others)`. The rows are new, so nobody waits for them. The guests are asked before, with `Begin`: `WhyClosedAsync` has no argument for a player, it reads `@me`, and in `Change.Command` that is always the host. **So each guest needs commands with their own `@me`**, made as `RoomDoor.Commands` makes them. With the wrong ones every guest of a host with the unlock gets in.
2. End: the change of each player, who is locked. Read `weekly_raid_weeks` for **the week of the entry** and the entry itself after the lock, `End`, save, `PlayerBox.GiveAsync`, `PlayerGuild.WonAsync` for every win with a reward that is not halved; its answer says whether it counted. Nothing shared is locked, so no order to keep.
3. Take the terms from `ConfigArchive.GetAsync` of the fight, as the room does for the drops. A core that the live config no longer knows must not keep back the rest: leave it out and log it, as `StageLooter` does.
4. `End` says `AlreadySettled`: give nothing and return what is saved. The state "paid" of the room and `settled_at` are written in one change, so they never differ.

5. **Over Monday:** a fight that began on Sunday counts for the raid week of its beginning, and for the guild week in which it was won (`Social/README.md`). Both are wanted. The result may show an old raid week beside a new guild week.
6. **The list of the weeks follows the one before.** Add a check like `EventBook.CheckFollows`: a new config must not change the boss or the rules of a week that has begun, nor what a full win of it gives. `RaidTerms.Check` sees one config only and cannot find that. For an emergency there is the switch.

To prove there: host with the unlock and guest without it (refused, nobody pays), host without it and guest with it, the start and its retry on both sides of Monday 04:00 with the same boss and other rules, an old entry that is still owed and stays, two rooms that end at one moment (`Task.WhenAll`, two servers), a kill between any two statements, the payment of a week later, a player who changes the guild during the fight.

## Deletion and export

`services.AddPlayerTables(...)`: all three `Removed` by `player_id`. `Show` everything. The triggers let rows go once their player has no row in `logins`. No `ILeavingAccount`: nobody else has anything of it. A fight that is running goes on for the others.
