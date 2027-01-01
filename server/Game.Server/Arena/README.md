# Arena

- `ArenaBook` with `ArenaRules`, `RatingBook`, `TryBook`, `OpponentList`, `SeasonCalendar`: all rules, no clock and no database.
- `ArenaTerms`: what `arena.json` says. `From` is the one place that reads it. The rank stands in the unlocks of `stages.json`, and the first `OpenArena` asks Progress/ for it (`progress_feature_locked`; `arena_locked` is only the word of the rules in here), the hour of a new season in `missions.json`.
- `ArenaService`: the calls. `ArenaKeeper`: what ends, a fight or a season, for the calls and for the job alike. `ArenaStore`: the SQL of `0011_arena.sql`.
- `ArenaRivals`, `ArenaTeams`: who could be fought, and with what. `ArenaFight`: a fight for the sim. `ArenaJudge`: the replay, with what Battles/ has.
- `ArenaSeasonJob`: every five minutes, on every server.
- `ArenaRankings`: the ranking of the Masters as one player sees it. `RankingCounts` and `RankingRoom`: what keeps it cheap. The SQL of `0045_arena_ranking.sql`.

## Without its numbers

With a version from before `arena.json` had rules it is closed for everybody, and the log says at the start what is missing.

What must hold is checked by the validator (`tools/validator/ArenaCheck.cs`) and by `ArenaTerms.Check`: `fightMs` is at least the time limit of a battle and three minutes, and the house teams fill a list. They go from weak ones up to the strongest players, or the strongest player lives off prey. `wins.weak` is empty on purpose. Healing 8000 is the value of the spec. Damage is 250 and not the 6000 of the spec: with 6000 most fights end in one second, and the 40 to 90 s of the spec are what counts (ruling R63).

**When the numbers of units, skills or items change, measure again** and set `damageBp` so that the median of all house teams lies in 40 to 90 s:

    dotnet test server/Game.Server.Tests --filter "FullyQualifiedName~ShippedArenaTests" --logger "console;verbosity=detailed"

It prints the seconds of each house team against itself and how often the attacker and each team win. Since T-145, with the level cap of 75 and 1.9% damage:

| The attacker | Fair fights: he wins | Median | A team against itself, median (from, to) |
|---|---|---|---|
| On auto. On, "Boss only" and the settings of a new unit are the same here (ruling R64) | 53% of 312 | 57 s | 77 s (33 to 175) |
| By hand (`CarefulPlayer` of the balance tool, made for bosses) | 41% | 55 s | 65 s (29 to 239) |
| On auto, both sides with `arts`, `true_arts` or `super_arts` | 53%, 48%, 51% | 57, 47, 40 s | |

With 1.7% the median of a team against itself was 91 s, with 2% that of `super_arts` 35 s. What follows was measured with the kits and levels before.

Since T-070 the defenders play by their own auto rules, and the side decides nothing. Before, the attacker won 99% on auto and 96% by hand, at any damage. The same 2.5% are still right for the length.

- **Who alone saves for the cheapest Arts wins 35%** against teams that use their `true_arts`, and about as much at every damage from 2 to 3.5%. More damage helps (40% at 4%), but then a fight is over in 33 s.
- **Some teams are too strong or too weak for their power**, and nobody could see it before: every team won as attacker and lost as defender. u01, u04, u05 and u06 together (`house_07`, `house_21`) win 97 to 100% of their fair fights,
  a team without u01 (`house_03`, `08`, `13`) 0 to 17%, and no damage from 1.5 to 4% changes that. The cure is in the units and in the list of house teams. `ShippedArenaTests.KnownAsOdd` names all of them.
- About one fair fight in a hundred lasts until the time limit, most of them two teams whose healers are left. The attacker loses those.

## A fight on the phone

`ArenaSetup.Make` (`sim/Game.Sim.FromConfig`) puts the fight together, here and on the phone. So both come to the same `StartHash`. What it does:

1. The rules of the config. `Status.HealingBp` is `HealingBp`. In every effect the three strengths per second (`MaxHealthPerSecondBp`, `CasterAttackPerSecondBp`, `BossCasterAttackPerSecondBp`) times `DamageBp` / 10000, rounded down: damage over time does not go through `ContentBp`.
2. `Mine` as in a battle on the first stage of the config, but each with `ContentBp` = `damage.contentBp` times `DamageBp` / 10000, and every auto setting that is "Boss only" is On (ruling R64), also those that a unit never got: no unit is a boss here. The app shows it so, and sends On when the player changes one to "Boss only" in the middle of a fight, because the sim takes a tap as it is.
3. `Theirs` made in the same way, with all actions and the own auto settings, then put on the other side as one wave with `IsTeam`: `StartX` is the width of the field minus `StartX`, slots 0. The sim lets such a wave play by its auto rules, and drops orbs for it.

`ArenaFight.Shown` writes a mode for every slot into the copy that goes into a fight: what the owner set, and where nothing was set that of a new unit. A copy whose rules the config does not allow any more is `arena_opponent_gone`.

**Fights from before T-070** end as they would have. The copy in them says at most which Arts and never has a mode, and that is how `ArenaSetup.Make` knows them, here and on a phone that got its update in the middle of a fight. Their defenders are enemies of the sim: Arts and items lie in `EnemySkill2` to `4`, the last of three items is left out, there are no orbs for them, and what is ready is used by chance. `ArenaTests.OldFights` holds three of them with the numbers of then. `ArenaSetup.AsBefore` can go when no fight from before is open any more, so a day after the update.

## Two players in one change

A fight between Masters that ends changes both. As in Social/ (`FriendStore.LockAsync`): after the lock of the own account, one statement locks the rows of both in `arena_players`, ordered by id. Nobody ever locks a second row of `players`. Who the other one is stands in the own open fight, and only own changes write that. Of the other row only the rating and the lost defenses are written. A start only looks at the other one, without a lock.

## Seasons

1. A fight cannot begin when it could last longer than the season.
2. Five minutes after the end (`Arena:SeasonGraceSeconds`) the job ends overdue fights, then keeps the table, once, together with the row in `arena_seasons`. When a fight cannot be ended, it waits an hour and then makes the table anyway, with a critical line in the log.
3. Each player in a change of their own: the reward into the mailbox, the row in `arena_paid`, the new season. All or nothing. A player who opens the Arena before the job comes does the same. A Master waits for the table until then: `SeasonTurns`.
4. Who was away for longer than `MostIdleDays` and did not fight is left where they are, and goes on when they come back, months later too.

Whoever kills the job, runs it ten days late or on five servers changes nothing: what is done is marked in the change that does it. The advisory lock only saves work.

The job keeps the connection that has this lock while each player's change opens one of its own. Everywhere else that is forbidden (server/README.md, "One connection at a time"). Here it stops nobody: a server runs this job once at a time, so it is never more than one connection that waits, and none of those it waits for waits for a further one. All it needs is a pool of two. `ArenaPoolTests` runs a whole season with that.

## The ranking

`IArenaRankingService` gives 50 places a page, up to place 1,000, and with the first page the own place with five neighbours on each side, wherever it is. For this season and the last one.

- **Who is in it:** a Master with enough wins for the table (`seasonMinWins`), so it always says what the table would say now. `arena_players.ranked` holds that, because no index can ask the config. Every save writes it (`ArenaBook.MarkOf`). When a config asks for another number of wins, the job puts it right with its next run.
- **Last season** comes from `arena_tables`. Until that is there the answer is `NotReady`, but only if there were Masters: in the first month of the Arena last season is empty. Whoever deletes the account leaves a gap, and nobody else moves: those places were paid.
- **Names.** Number, name and portrait only of somebody who may have a public name by age, whom this player could meet in a room of strangers now, and none blocked the other. Everybody else has a place and a rating and nothing more, whatever the reason. It is asked anew for each answer, and nothing about people is kept. The portrait is the first unit of the defense team: players have no picture of their own. A name can be reported from here (`NamePlace.ArenaRanking`).
- **One moment.** Everything in an answer is read in one snapshot (`REPEATABLE READ`), so no page is half of a season. From the second page on the app sends the `Season` of the first, and gets `arena_ranking_over` when the month has ended since.
- **From page to page.** The app sends back `Next` of the page before, and the next page goes on right behind its last line. So nobody is repeated or left out because others moved. Only who crosses that line in between is on both pages or on none. The mark holds the id of a player, so it is closed (AES-GCM) with a key that all servers read from `arena_ranking_key`, for this player and this season alone, and it is another one each time. Without `Next` the page is counted from the top.
- **Places.** Equal ratings share the better one, as in the table. Up to place 1,000 they are counted anew each time. Behind it they come from how many have which rating, which a server counts once in `Arena:RankingFreshSeconds`: one more than there are with a higher rating. The rating itself is always the one of now.
- **How the places changed since the week began,** without writing down half a million places each week: the first change of a player in a week keeps the rating from before (`ArenaStore.KeepWeek`), and the job writes one row with how many had which rating. Out of these two comes the place of then, exact also when the job was days late. Nothing is compared in the week in which a season begins.
- **Fights go first.** At most `Arena:RankingsAtOnce` read it at the same time on a server. The others wait, and after `Arena:RankingWaitSeconds` they hear "try again". It takes no lock.
- **Old tables.** `arena_tables` and `arena_paid` go `Arena:TablesKeepDays` after the end of their season, 400 by default. A line stays as long as its player still stands in that season, so has not been paid. The row in `arena_seasons` stays for ever: without it a Master who comes back would wait for a table.

`RankingSizeTests` with `RANKING_MASTERS=500000`, server, database and readers on one machine with 4 cores (2026-12-28):

| What, with 500,000 Masters | Time |
|---|---|
| The first page, for the first one and for one in the middle | half within 5 and 8 ms, the slowest of 40 11 ms |
| The last page, counted from the top or behind the one before | half within 5 ms |
| The one answer in ten seconds that counts all Masters anew | about 105 ms |
| The same of last season | half within 4 to 5 ms, the slowest 11 ms |
| A fight begun and given up, with nobody looking | half within 18 ms |
| The same while 64 phones ask for pages without a pause | half within 34 ms, the slowest of 20 118 ms. They share the 4 cores |
| How a week began | 0.5 s, once a week |
| The table at the end of the season | 8 s |

## What a phone never learns

- Who the other one is, beyond the name and the digits of somebody whom this player may meet. A line of the list has a random id of its own, the power, the rating between Masters, and the units. The fight has their numbers and their auto settings, without the ids of the units or luck. The phone plays the other team, so it needs the settings: whoever reads the answer of the server knows the rules by which it will fight. No screen shows them.
  Whoever reads the answer of the server learns this of each unit: its kind and tier, HP, ATK and DEF, the kinds of its three items, and strength, power and cooldown of their abilities, from which the level and the breaks of an item can be worked out. The phone cannot make the same fight without them. There is no id of an item in it. So a child can be in the Arena like everybody: nobody can find, write to or recognise them. `ArenaNames` (`PlayerNames/`) asks the age check of Privacy/ and the blocks before an opponent gets a name and digits. Whoever may not be shown has neither, and nothing says why.
- Why somebody cannot be fought: blocked by either side, account about to be deleted, too many lost defenses, a unit that the config no longer has. All of them are `arena_opponent_gone`.

What is left, and accepted: two friends can meet by luck, and see it by the teams. In sum they win nothing by it: `ArenaRulesTests.NoRatingFromNothing`.

## Decisions

- **Another end than the phone, or too many replays: lost.** Battles/ gives the cost back there. Here that would be the way out of every losing fight. The start refuses an app with another config or another version of the sim (`update_needed`). A fight that a server with another version began is won or taken back with its try, also when it is given up or its time runs out: Battles/README.md, "An app that is too old". Else only when the server itself cannot play the fight, or would begin another one than it did (`StartHash`: another version of the server began it), or its own time limit (`Battles:ReplaySeconds`) ended one of the replays (`cut_short`), the fight is taken back with its try, and the log has an error.
- **No check for a report that comes too early.** It wins nothing: a fight needs a try, and the replay decides.
- **The power for the list** is that of the best team a player could make with the best equipment, worn or not. Else taking all off would bring easy prey.
- A saved copy never changes. One that does not say what its items are worth is fought with items as the config has them, by the server and the phone alike. A copy is kept as long as it is the newest or a list has it. A begun fight keeps both teams itself.

## When an account is deleted

`ArenaLeaves`: what the export shows of each table, and what becomes of it. The rule: for everybody else it is as if that player had only stopped to play. Nobody loses a point, a place or a try by it, and nobody meets a deleted player.

| What | From the wish on | When the account goes |
|---|---|---|
| Lists of others | Not drawn any more. A line from before is refused: `arena_opponent_gone` | The line goes, the others stay |
| A fight of somebody else against the account | Goes on | Goes on, because it has both teams in it. A win brings its reward and its points, a loss costs as always |
| The own open fight | Goes on: the wish can be taken back | Lost. The other Master gets the points |
| The defense copies, the own list, the own fights | Stay | Go |
| A season that is over and has no table yet | | The table is made without the account |
| A season with a table and without pay | | The line goes, all others keep their place and their pay. The account gets nothing any more |

- The number of the account stays with others in two places, `arena_fights.rival_id` for `Arena:KeepDays` and `arena_players.met` for a day. It leads to nobody.
- `ArenaLeaves.GoesAsync` takes the locks in this order: the lock against a new table (shared), the rows of `arena_players` by id, the own copies. A list that is being saved locks the copies on it first, by id, and leaves out who is gone. The table of 500,000 Masters takes 15 s, once a month: a deletion in that moment is tried again by the job, and "at once" says that the server is busy.

## Measured

`ArenaSizeTests` with 1,000,000 players, on the 4 cores that eight agents shared (2026-12-25):

| What | Time |
|---|---|
| A list, everybody within reach | half within 33 ms, the slowest of 20 81 ms |
| A list, one of 400 within reach | half within 54 ms, the slowest of 20 167 ms |
| The table of 500,000 Masters | 15 s, in one change, during which only Masters of the old season wait, as before |
| Paying | 410 players a second for one job: a million in about 41 minutes. Whoever opens the Arena meanwhile is paid at once |
| Removing old copies, once an hour | 0.7 s |

## Not here

- The shop for medals: T-060.
- The screen of the ranking. Everything it needs is in `IArenaRankingService`: the gold, silver and bronze plates are the places 1 to 3, which can be shared.
