# Arena

- `ArenaBook` with `ArenaRules`, `RatingBook`, `TryBook`, `OpponentList`, `SeasonCalendar`: all rules, no clock and no database.
- `ArenaTerms`: the numbers that the config cannot say yet. The one place to change with T-055.
- `ArenaService`: the calls. `ArenaKeeper`: what ends, a fight or a season, for the calls and for the job alike. `ArenaStore`: the SQL of `0011_arena.sql`.
- `ArenaRivals`, `ArenaTeams`: who could be fought, and with what. `ArenaFight`: a fight for the sim. `ArenaJudge`: the replay, with what Battles/ has.
- `ArenaSeasonJob`: every five minutes, on every server.

## What the Arena waits for

Until all is there it is closed for everybody, and the log says at the start what is missing.

| What | Who brings it |
|---|---|
| `arena.json`: every value of `ArenaRules` and `ArenaTerms` | T-055 |
| The numbers of equipment (`IItemNumbers`) | The feature that registers them, as for battles |

For the config: `fightMs` at least the time limit of a battle and three minutes (the start checks it). `weakWinReward` empty. House teams from weak ones up to the strongest players, at least as many as fit on a list, or the strongest player lives off prey. Damage 6000 and healing 8000 are the values of the spec; 40 to 90 seconds for a fight must be measured with real units.

## A fight on the phone

The phone does what `ArenaFight.Begin` does, and gets the same `StartHash`:

1. The rules of the config. `Status.HealingBp` is `HealingBp`. In every effect the three strengths per second (`MaxHealthPerSecondBp`, `CasterAttackPerSecondBp`, `BossCasterAttackPerSecondBp`) times `DamageBp` / 10000, rounded down: damage over time does not go through `ContentBp`. `EnemySkill2` is one more slot in `ArtsDamageUpSlots`.
2. `Mine` as in a battle on the first stage of the config, but each with `ContentBp` = `damage.contentBp` times `DamageBp` / 10000.
3. `Theirs` made in the same way, then turned into one wave of enemies: `StartX` is the width of the field minus `StartX`, slots 0, no auto settings. The basic attack and the skill stay. Into `EnemySkill2` to `4` go, in this order: the Arts they chose (or the next lower, or the next higher they have), then their items by slot. With Arts and three items the last item is left out.

**Why so:** the sim plays auto rules and drops orbs only for the side of the players. An enemy uses whatever is ready, by chance. So of a defender's own auto settings only the choice of Arts counts. The others are saved in the copy for the day the sim can play them.

## Two players in one change

A fight between Masters that ends changes both. As in Social/ (`FriendStore.LockAsync`): after the lock of the own account, one statement locks the rows of both in `arena_players`, ordered by id. Nobody ever locks a second row of `players`. Who the other one is stands in the own open fight, and only own changes write that. Of the other row only the rating and the lost defenses are written. A start only looks at the other one, without a lock.

## Seasons

1. A fight cannot begin when it could last longer than the season.
2. Five minutes after the end (`Arena:SeasonGraceSeconds`) the job ends overdue fights, then keeps the table, once, together with the row in `arena_seasons`. When a fight cannot be ended, it waits an hour and then makes the table anyway, with a critical line in the log.
3. Each player in a change of their own: the reward into the mailbox, the row in `arena_paid`, the new season. All or nothing. A player who opens the Arena before the job comes does the same. A Master waits for the table until then: `SeasonTurns`.
4. Who was away for longer than `MostIdleDays` and did not fight is left where they are, and goes on when they come back, months later too.

Whoever kills the job, runs it ten days late or on five servers changes nothing: what is done is marked in the change that does it. The advisory lock only saves work.

## What a phone never learns

- Who the other one is. A line of the list has a random id of its own, the power, the rating between Masters, and the units. The fight has their numbers, without the ids of the units, luck, or the auto rules. So a child can be in the Arena like everybody: nobody can find, write to or recognise them. **A name on this list would need the age check of Social/ first.**
- Why somebody cannot be fought: blocked by either side, account about to be deleted, too many lost defenses, a unit that the config no longer has. All of them are `arena_opponent_gone`.

What is left, and accepted: two friends can meet by luck, and see it by the teams. In sum they win nothing by it: `ArenaRulesTests.NoRatingFromNothing`.

## Decisions

- **Another end than the phone, or too many replays: lost.** Battles/ gives the cost back there. Here that would be the way out of every losing fight. The start refuses an app with another config. An app with another version of the sim it cannot refuse, because no app says which one it has: such an app sees another `StartHash` and must not play on, and if it does, it loses. Only when the server itself cannot play the fight, or its own time limit (`Battles:ReplaySeconds`) ended one of the replays (`cut_short`), the fight is taken back with its try, and the log has an error.
- **No check for a report that comes too early.** It wins nothing: a fight needs a try, and the replay decides.
- **The power for the list** is that of the best team a player could make with the best equipment, worn or not. Else taking all off would bring easy prey.
- A saved copy never changes, and is kept as long as it is the newest or a list has it. A begun fight keeps both teams itself.

## For the deletion of an account (T-062)

`arena_players`, `arena_offers`, `arena_fights`, `arena_tables`, `arena_paid` and `arena_defenses` hold rows by `player_id`. Beside that:

- Rows of `arena_offers` with the account as `rival_id` go too, before its `arena_defenses`: the key between them refuses otherwise. That line is gone from a list, nothing else.
- Fights of others with it as `rival_id` stay without the id, or the ratings of the living cannot be explained. The guard of `arena_fights` refuses a change of `rival_id` today: T-062 needs an exception there in its migration, as for its other tables.
- Take the row of `arena_players` first (`ArenaStore.LockAsync`): a fight of somebody else may be ending just now. If the row is gone when it does, nobody gives or takes points (`ArenaBook`).
- From the start of the deletion on nobody is offered it or can begin against it: `IPlayersWho`.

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

- A call for the table of the Masters. It is kept in `arena_tables` for the day the screen has one. Showing it needs names, and those the age check.
- The shop for medals: T-060.
- `arena_paid` and `arena_tables` are never cleaned up: one row for each player and month.
