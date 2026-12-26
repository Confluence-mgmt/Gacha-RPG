# Weekly Raid

Spec 13.3 and 13.4. One boss from Monday 04:00 UTC to the next Monday, five levels, as many tries as a player wants. It is fought in a raid room. **Closed until the config has its numbers** (T-055).

| Class | Is |
|---|---|
| `RaidBook` | The rules: which raid it is and what somebody gets. No clock, no database, no dice of its own |
| `RaidTerms` | Every number, and `Check`, which finds terms that make no sense. The one place to change with T-055 |
| `RaidSetup` | Puts the rules of the week into a battle, as data for `Game.Sim` |
| `RaidState`, `RaidEntry` | What is saved: a player's week, and a player's fight |

## What holds

- **Week.** The list in the config says which boss comes in which week. The time decides, so the change needs no start of the server. A new order is a new line that begins in a coming week, so it never changes the week that is running. A fight keeps the week in which it began (`RaidEntry.Week`): `End` takes the state of that week and refuses any other.
- **Rewards.** Gold and materials with every win. Cores, stones, crystals and the frame only with the first three wins of a week, whatever the level. The crystals stop at seven for the week, and three full wins of any level, also the first, are enough for them. The frame comes once for ever.
- **Rules of a boss.** Three, by name. A line of the weeks can name three others for the same boss. A rule is a list of changes to stats, for the boss or for the whole team, that last for the fight. The sim plays them as passives. `Check` keeps a week winnable: each change has a limit, and what the rules of a week take off one hit together, or off the attack of the team, has one too.
- **Gate.** The table of the unlocks (`IPlayerUnlocks`) decides, with its row in the config: rank and an awakened unit. Everybody in the room needs it, guests too. As everywhere, what was open once stays open.
- **Guild.** A win of somebody who did something counts for the guild in which the player was when the fight began, after the three full wins too.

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
- **Two rooms that end together:** the rules count one after the other. That nobody reads the same state twice is the lock of the player.

**From elsewhere (R19):** fighting on without the full reward until the week turns is the known "loot lockout" of raids: the boss can be beaten any number of times, the loot comes only so often until the reset (Blizzard Support, us.support.blizzard.com/en/help/article/269958; read as a search result, it speaks of one time and not of three). The numbers are those of the spec. Everything else is made of what the project has: `GameCalendar`, `RoomRules`, `UnlockBook`, `DropTable`. For the list of the weeks nothing was looked up.

## What the config has to say (T-055)

Until all of it is there, `RaidTerms.From` gives no terms and the names of what is missing, and every question is answered with `Closed`.

| Missing | Where |
|---|---|
| Bosses with their levels in order, and for each level a row with a stage. Its boss needs an enemy of the kind `weekly_raid`, else the room takes it for an open raid | `raids.json`, `enemies.json` |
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

# On the server

| Class | Is |
|---|---|
| `WeeklyRaids` | What the room asks and tells (`IRoomRaids`): who may come in, the rules, the entries of the start, the reward of each winner |
| `WeeklyRaidService` | The page: `IWeeklyRaidService.GetWeeklyRaid`, a read. A fight is begun and ended by the room |
| `RaidBooks` | The rules for one config: the live one, or the one that a fight began with. The share of idle players is always the one of the rooms |
| `RaidStore` | All SQL for the three tables of `0014_weekly_raid.sql`, but for `RaidCleanup` |
| `RaidCleanup` | Removes old entries of fights |

| When | What happens here |
|---|---|
| Room opened, raid chosen, somebody sits down, before each start | Closed, no raid now, another week, or the unlock. The host first, then each guest with the own `@me` (the room does that) |
| Before anybody pays | `RulesAsync`: **the one moment that decides the week.** Its answer is played, and goes along into the change, also when that is tried again after Monday 04:00 |
| `Rooms.Start`, change of the host | The unlock of the host once more, then one entry for each player |
| `Rooms.Win`, change of each winner | The entry is marked as paid, the week of the entry is loaded, `RaidBook.End`, week and frame are saved, `PlayerBox.GiveAsync` |

- **Once:** `paid_at` of the entry and "paid" of the room are written in one change. A second time is a fault of ours: it throws, and nothing is given.
- **Whoever left, lost or was cancelled** is never told of. The entry stays open and goes by age.
- **The guild** is the room's business: `PlayerGuild.BeginAsync` at the start, `WonAsync` for whoever did something. So no guild stands here. An idle win never counts for it, also not one of the first
  three of a day that give everything (ruling R62).
- **Over Monday:** a fight that began on Sunday counts for the raid week of its beginning, and for the guild week in which it was won. The result may show both.
- **Items that the live config has lost** are left out and logged, the rest comes.
- **A server that does not know the raid** (an old one during a deploy, or after a rollback) pays nothing of a won fight. With the level in `raids.json` but without the numbers, `WeeklyRaids` still claims
  it, and `WonAsync` throws. Without the level nobody claims it, and the database refuses "paid" while the entry is open. Both times the whole change is rolled back, an error is logged at each try, and
  the reward stays owed until a server that knows the raid pays it.
- **So a raid should stay in `raids.json`** while somebody can still be owed something for it: else it stays owed until it is back. Taking it out of the list of the weeks is enough.
- **A changed week:** if the live list has another boss than the one that players have fought in this week, the start writes a critical line. It starts all the same, because a broken boss may have to go.
- **Switch:** the one of the rooms. An own one would need a line in `SwitchBoard.Features` and a call that changes something, and this feature has none.
- **Locks:** everything is the player's own and under the player's lock. The entries of guests are new rows, so nobody waits for them.
- **Clean-up:** entries older than `Rooms:KeepDays`, never one for which the room still says "fighting" or "owed": without it nobody could say for which week it counts. The database refuses the same.
- **Deletion:** all three tables go with the account.

## For a ranking (R59, not in the launch)

The page of the reference game has two tabs (points, highest damage) and three views (best, friends, you). What is stored answers:

| Question | From |
|---|---|
| Most wins of a week, and who had them first | `weekly_raid_weeks`: `wins`, `last_win_at` (the end of the fight, not the payment). Needs an index on `(week, wins DESC, last_win_at)` when the first page asks |
| Points by level, for this week and the last ones | `weekly_raid_fights`: each paid fight with its raid, for `KeepDays`. How many points a level has is for the config to say |
| Friends, you | The same with the list of friends |
| Highest damage | `weekly_raid_weeks.best_damage` is there and **empty**: `RoomRaidWin` has no damage of a player. The sim has it in its events. The room has to add it up for each seat, save it in `room_fighters` with the end, because it may be paid by another server, and hand it over |

## For the screens

- Before "ready": `FullWinsLeft`, only the own. The others do not see it.
- `RoomRaidReward.Halved`: say that the player did nothing, and that one tap prevents it.
- The three idle wins of a day are those of all rooms: idle Giant Boss wins use them up too. The text must not promise three for the raid.
- A text for the reason `WeeklyRaid.Win` in the mailbox, and for each code of `WeeklyRaidErrorCodes`.
