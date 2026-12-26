# Weekly Raid

Spec 13.3 and 13.4. One boss from Monday 04:00 UTC to the next Monday, five levels, as many tries as a player wants. It is fought in a raid room. Its numbers stand in `raids.json`.

| Class | Is |
|---|---|
| `RaidBook` | The rules: which raid it is and what somebody gets. No clock, no database, no dice of its own |
| `RaidTerms` | Every number. `From` is the one place that reads them, and `Check` finds terms that make no sense |
| `RaidSetup` (`sim/Game.Sim.FromConfig`) | Puts the rules of the week into a battle, as data for `Game.Sim`. The phone uses the same code, or its fight had another start hash |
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

## What the config says

| What | Where |
|---|---|
| Bosses with their levels in order, and for each level a row with a stage. Its boss is an enemy of the kind `weekly_raid`, else the room takes it for an open raid | `bosses` and `raids` in `raids.json`, `enemies.json` |
| Each level: gold and materials for every win (`always`), cores, stones and at least 3 crystals for a full win (`full`, `crystals`), no gold there. The last one: its frame | `raids` |
| Levels and rules of a boss, full wins and crystals of a week, the most that one change adds and that the rules of a week take away | `rules` |
| The rules by name, with rows of `effects.json` for the boss and for the team | `bossRules` |
| From which week on which bosses, one after the other, and other rules for one of them | `weeks` |
| Rank 20 and an awakened unit | `rules.unlocks` in `stages.json` |

A version from before these has no Weekly Raid: `RaidTerms.From` names what is missing, and every question is answered with `Closed`. Four values have a home and get no second one: the beginning of day and week (`missions.json`), the three idle wins in full and the half (`rooms.json`), the chance of a halved drop (`drops.json`).

**A raid never leaves `raids.json`**, only the list of the weeks: somebody may still be owed something for it.

# On the server

| Class | Is |
|---|---|
| `WeeklyRaids` | What the room asks and tells (`IRoomRaids`): who may come in, the rules, the entries of the start, the reward of each winner |
| `WeeklyRaidService` | The page and the ranking, both reads. A fight is begun and ended by the room |
| `RaidRanking`, `RaidDamage` | The ranking for one player, and what the end of a fight adds to it |
| `RaidBooks` | The rules for one config: the live one, or the one that a fight began with. The share of idle players is always the one of the rooms |
| `RaidStore` | All SQL for the three tables of `0014_weekly_raid.sql` and `0023_raid_ranking.sql`, but for `RaidCleanup` |
| `RaidCleanup` | Removes old entries of fights |

| When | What happens here |
|---|---|
| Room opened, raid chosen, somebody sits down, before each start | Closed, no raid now, another week, or the unlock. The host first, then each guest with the own `@me` (the room does that) |
| Before anybody pays | `RulesAsync`: **the one moment that decides the week.** Its answer is played, and goes along into the change, also when that is tried again after Monday 04:00 |
| `Rooms.Start`, change of the host | The unlock of the host once more, then one entry for each player |
| `Rooms.Win`, change of each winner | The entry is marked as paid, the week of the entry is loaded, `RaidBook.End`, week and frame are saved, `PlayerBox.GiveAsync` |

- **Once:** `paid_at` of the entry and "paid" of the room are written in one change. A second time is a fault of ours: it throws, and nothing is given.
- **Whoever left, lost or was cancelled** is never told of by `WonAsync`. The entry stays open and goes by age. Only the ranking looks at those who left or lost.
- **The guild** is the room's business: `PlayerGuild.BeginAsync` at the start, `WonAsync` for whoever did something. So no guild stands here. An idle win never counts for it, also not one of the first
  three of a day that give everything (ruling R62).
- **Over Monday:** a fight that began on Sunday counts for the raid week of its beginning, and for the guild week in which it was won. The result may show both.
- **Items that the live config has lost** are left out and logged, the rest comes.
- **A server that does not know the raid** (an old one during a deploy, or after a rollback) pays nothing of a won fight. With the level in `raids.json` but without the numbers, `WeeklyRaids` still claims
  it, and `WonAsync` throws. Without the level nobody claims it, and the database refuses "paid" while the entry is open. Both times the whole change is rolled back, an error is logged at each try, and
  the reward stays owed until a server that knows the raid pays it.
- **So a raid should stay in `raids.json`** while somebody can still be owed something for it: else it stays owed until it is back. Taking it out of the list of the weeks is enough.
- **A changed week:** if the live list has another boss than the one that players have fought in this week, the start writes a critical line. It starts all the same, because a broken boss may have to go.
- **Switch:** the one of the rooms, and an own one, `WeeklyRaid`. This feature has no call that changes something, so `RoomSwitch` asks for it, for each raid whose boss is of the kind `weekly_raid`. New rooms and new fights stop, the line for strangers too. What has begun ends, is paid and counts for the ranking. The page and the ranking stay open.
- **Locks:** everything is the player's own and under the player's lock. The entries of guests are new rows, so nobody waits for them. The one exception is the best damage: the end of a fight writes the weeks of all its players, in the order of their ids, after `logins`, `room_fights` and `room_fighters`.
- **Clean-up:** entries older than `Rooms:KeepDays`, never one for which the room still says "fighting" or "owed": without it nobody could say for which week it counts. The database refuses the same.
- **Deletion:** all three tables go with the account.

## The ranking (R59)

`IWeeklyRaidService.GetWeeklyRaidRanking`: this week or the last one, by the highest damage in one fight or by wins with a reward. The first hundred, the own place, and the friends. Only a read.

**Where the damage comes from.** Only from the sim of the server (`RaidFight.DamageOf`). The app sends none.

| Case | Counts |
|---|---|
| What a seat's units took from the enemies, also what burns on | Yes. A blow counts no more than the enemy had left: all seats of a won fight together make up its health, and the last blow decides no ranking by chance |
| No input at all, connection lost | Yes, all of it: the units were there |
| Left on purpose | What was done until then. What auto does afterwards is nobody's |
| Fight lost, or everybody left | Yes. It is no win |
| Fight cancelled, because the server was gone | No. Nobody knows |

**Where it is kept.** `room_fighters.damage` in the transaction of the end, once, and right after it in the same transaction the best of the week in `weekly_raid_weeks` (`RaidDamage`, `RaidStore.KeepBestAsync`). The week is the one of the entry. So a week can have a row without a win. If the second part fails, the end and the rewards go on without it, the log has an error, and the next fight of that player in the same week makes up for it: it looks at all fights of the week.

**Order.** Whoever reached the same first stands first, by the end of the fight.

**Who is who.** No id leaves the server, only the six digits (`Tag`) by which players know each other everywhere. Friends always have theirs. Anybody else has it only if these two could meet in a room of strangers now (`AccessTable`, `CoopWithStrangers`) and none blocks the other. Else the row stays, with its place and `Tag` 0, and does not say why. A row that is missing would say that somebody is hidden there.

**What it costs.** The first hundred are the first hundred lines of an index, friends are looked up by the primary key, and the own place is a count, so the last one costs most. Measured by `RaidRankingSizeTests` with `RAID_FIGHTERS=100000` and as many in the week before, everything on one machine that others used too: a page has 1.0 to 1.5 kB. In Postgres the first hundred and the friends take under 0.1 ms each and the count 16 to 50 ms. The whole call for somebody near the end: half of them within 34 to 51 ms, the slowest 109 ms. That holds on a Monday too, when Postgres has not yet counted the new week: the test asks for the plans in both cases.

**Open, for the balance (T-070):** the damage of a fight is at most the health of its enemies. So everybody who beats the highest level alone has the same number, and the first one of the week leads. Another measure, such as the time, or a boss that nobody can empty, is a question of the rules and the numbers, not of this code.

**Not there:** points by level, which the reference game has as well. How many points a level has is for the config to say. `weekly_raid_fights` has each paid fight with its raid, for `KeepDays`.

## For the screens

- Before "ready": `FullWinsLeft`, only the own. The others do not see it.
- `RoomRaidReward.Halved`: say that the player did nothing, and that one tap prevents it.
- The three idle wins of a day are those of all rooms: idle Giant Boss wins use them up too. The text must not promise three for the raid.
- The texts for the mailbox and for each code of `WeeklyRaidErrorCodes` are in `strings/text/raid.en.json`. A new code without one is red (`StringsTests`).
- Ranking: `Tag` 0 is a player who is not shown. One text for all of them, and no reason. `Friends` has places of its own, `Me` the one among all.
