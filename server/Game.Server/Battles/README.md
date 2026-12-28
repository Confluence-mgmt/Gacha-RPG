# Battles

The phone plays, the server decides. `StartBattle` fixes the seed, the team with all its numbers, and the config. `FinishBattle`
gets only what the player tapped, plays the battle again with `Game.Sim`, and answers from that alone. One battle at a time.

| Class | What it is for |
|---|---|
| `BattleService` | the calls, and the order of things inside a change |
| `BattleStore` | all SQL for the table `battles`. All times are the clock of the database |
| `BattleChecker` | decides how a finished battle ended. Changes nothing, so it runs before the change |
| `Replay` | plays a battle again. Pure: no database, no clock |
| `ReplayRoom` | where replays run: threads of their own, a few at once |
| `ChecksUnderWay` | one check for each player, and one for the same finish however often it is sent |
| `Fighters` | the one way in which a unit of a player becomes a unit of a fight |
| `BattleCleanup` | deletes battles that ended more than `KeepDays` ago |
| `TeamXp` | the XP of the units of a team after a win, for battles and rooms |
| `BattleRewards` | what a win brings, through `AutoSeller` of `Selling/` (drops) and so `PlayerBox`, in the change that ends the battle |
| `Seams.cs`, `Plugs.cs` | what a battle needs from other features, and who gives it |

## The same fight in the app

The app works out no numbers. `BattleInfo.Units` holds HP, ATK and DEF with level, breaks, boosts and items in them, and the worn
items by slot, with what their abilities are worth (`Worn`). The app does two things, and gets the same fight:

1. each `BattleUnit` becomes a `PlayerUnit`, field by field, like `Fighters.ToSim`, with its tier and with `Worn`: what the abilities of its
   items are worth. Without it an item would do what the config says, which is what it does at its last level;
2. `Battle.Create(RulesFromConfig.Make(config), SetupFromConfig.Make(config, info.Stage, units), info.Seed)`, with the config whose
   hash is `info.ConfigHash`.

`BattleFingerprint.Of(rules, setup, info.Seed)` (`sim/Game.Sim.FromConfig`) of what went into `Create` has to be `info.StartHash`. It covers
every number of the rules and both teams, every action, item and auto setting. If it is another one, this app would fight another fight: give up at once, nothing is lost,
and ask for the update. To show the numbers of a unit outside a battle, use `UnitGrowth.StatsOf` and `ItemWorkshop.NumbersOf` as
`Fighters.Make` does: whole numbers, unit first, then the stats of each item added.

Rooms and the Arena call `Fighters.Make` too, with their own `playerSlot`, and keep the result with the fight.

## From start to end

- The app keeps the taps on the phone, and sends all of them at the end. After a restart `GetOpenBattle` gives the same seed, team
  and config, so it can play the saved taps again and go on (`client/Assets/Game/Resume/README.md`).
- The time to finish is the time limit of the battle (`combat.battle.timeLimitMs`) and ten minutes more. The server cannot see when
  an app was closed, so it counts from the start: whoever is away for ten minutes in the middle can still finish. Pausing longer
  than that costs the battle, not the energy.
- After that `battle_too_late`. Giving up brings back what was paid, and so does the next `StartBattle`, which closes the old one
  in the same change. A battle that was fought and lost brings nothing back.
- `try_again` means that the server is busy. Nothing has changed, send the same request again.
- A newer config does not matter: `Configs/ConfigArchive.cs` finds the old one. If this server cannot read it any more, the battle
  ends as `CannotCheck`: no reward, the cost comes back, and it is logged as an error, because it is our fault. An app that no longer
  has the config of its open battle gives it up.
- Every answer says what energy moved and what there is now. `BattleInfo.CostBack` is what giving up would bring, and
  `BattleInfo.Closed` names an older battle that this start has ended.
- A bad line: send the same finish again, as often as needed. It waits for the replay that is under way, or finds its verdict.

## An app that is too old

Two checks stand side by side before every fight, here, in the Arena, in the rooms and in the line of `Matching/`. The first one goes first:

| Sent | Is it another one | Refused with | What helps |
|---|---|---|---|
| `SimVersion`: `SimInfo.Version`, the **rules** of the fight, which are code | older, newer or not said (0) | `update_needed`, everywhere (`SimDoor`) | another app, from the store |
| `ConfigHash`: the **numbers** and the content, which are data | any | `battle_other_config`, in rooms and the line their own `..._wrong_config` | loading the config, without the store |

Rooms and the line also have `RoomsVersion` for their messages. A refusal takes nothing: no energy, no try, no line of the list, no seat, and an older battle stays as it was. When and how the number goes up: `sim/README.md`, "A new version of the sim".

**The update comes in the middle of a fight.** The row says with which version it began (`sim_version`). A server with another one still plays it again with its own rules. If it comes to the same win as the phone, it is a win. Everything else
(another end, a defeat, giving up, coming too late) costs nothing: the energy or the try comes back, no rating moves, and it is none of the few refunds of a day. That is generous to whoever was about to lose, once for each update, because
nobody can say how it would have gone on. To the player a battle is then `CannotCheck`, a fight of the Arena `NotCounted`. An updated app goes on with an open fight from its start, or gives it up.

`StartHash` stays the last guard: it finds two builds that have the same number and still would not begin the same fight.

## When the server comes to another end

The answer is `Differs`: no reward, the cost comes back, the battle is over. Tell the player to update the app: after five a day
(`BattleTerms.CheckedRefundsADay`) the cost does not come back any more. An older app, a mistake of ours and a changed log look the
same from here, so nobody is called a cheater. The log line names the app version and both ends, and the row keeps the phone's
request (`phone_log`, five a day for each player), so it can be played again to find out why. Many of them from one app version
mean that the sim changed without a new `SimInfo.Version`.

## What a cheater can and cannot do

Holds:

- No invented win, team, seed, config or stage. Everything but the taps comes from the server's own row.
- Taps are only what a player could tap. Impossible ones are `battle_bad_log`. Taps that the sim refuses (a unit that has fallen, a
  skill that is not ready) do nothing, here as on the phone, and are no mistake.
- A battle ends once: the row is locked, the end is written once, and a trigger refuses a second one. The rewards are in the same
  change. Another request id gets `battle_over`, the same one gets the first answer.
- Drops are rolled at the end with random numbers of the server, never from the seed. Nobody can know them before.
- Giving up again and again brings no better seed. The next battle in that stage has the same one, until one was won or lost, ended by a
  fault of ours (`cannot_check`), another config came, or a day has passed since the player first got it. Not when it was checked too
  often (`too_many_replays`): that lies in the hand of the player.
- One open battle, so no energy can be stored in open ones (R47). The unique index `battles_one_open` holds it too.

Does not hold, and cannot in this design (spec 4.4 has the phone play first):

- **The phone knows the seed before it plays.** A changed app can try the same battle at home as often as it likes and send the best
  try, or let a program look for good taps. The server proves that the taps lead to the win, not that a person made them, nor that it
  was the first try. The gain is a win with a team that can win: no more drops, and no less energy.
- The same for time: the server does not ask how long it took, because the app has a double speed and a closed app may resume.

So what is worth a lot must not hang on one solo battle being played honestly. The Arena and the rooms run on the server or are
replayed from inputs that the server itself had in order.

## Limits

Guests are free, so one player may not cost more than a little. What a finish has to pass before the server plays anything, in this order:

1. its shape, and one finish of the player at a time (four more may wait);
2. the battle is there, open and in time, and the request id is new. A known id gets its first answer or a refusal;
3. taps that are possible (`battle_bad_log`), and no more ticks than anybody can have played since the start by the clock of the database
   (`battle_too_early`): 30 a second, times the fastest of `combat.auto.soloSpeeds`, and one second more. The battle stays open;
4. a place in the line, and one more replay of this battle allowed. The count is written before the replay begins.

| Limit of the rules, `BattleTerms` | Value | After that |
|---|---|---|
| `MostReplays` of one battle, also those that hung or that nobody waited for | 5 | the next finish ends it as `CannotCheck`: no reward, and the cost comes back within the next limit |
| `CheckedRefundsADay`: `Differs`, `CannotCheck`, and giving up after a replay, in 24 hours | 5 | the battle ends without a refund, logged. Giving up a battle that was never sent always brings the cost back |
| `StartsWithoutResultAnHour` | 60 | `battle_too_many_starts`. Lost battles do not count |

| Limit of the server, `BattleSettings` (section `Battles`) | Value | Why |
|---|---|---|
| message | 64 KB | for every call, `Wire` |
| `MostTaps` | 4,000 | seven a second for ten minutes |
| `MostTicks` | 36,000 | twice the time limit of today. With less than the time limit the server does not start. A replay also stops at the tick that the phone names |
| `ReplaysAtOnce` | 2 | each keeps one core busy. Set it to the cores minus one or two |
| `ReplaysWaiting` | 64 | the next one gets `try_again` at once |
| `ReplayWaitSeconds` | 10 | then `try_again` |
| `ReplaySeconds` | 5 | then the replay is ended, `try_again`, and an error in the log |
| `KeepDays` | 30 | then `BattleCleanup` deletes the row |

A replay holds no connection and no lock. The counts of a battle and a player are in the database, so they hold for all servers
together. The line and the verdicts under way are of one server.

## What a finish costs

Measured by `ReplayTests.ReplaysInASecond`, Release, 2026-12-25. GitHub gives fast and slow machines, and the same fight took twice as
long on a slow one:

| Fight | One replay, fast machine | slow machine | Finishes a second for one core |
|---|---|---|---|
| the dearest we know, `WorstFight`: 4 units on auto, 12 items, 12 passives, stacking effects, waves of 5, 5 and 20 enemies, 15,976 ticks | 120 to 160 ms | about 330 ms | **3 to 8** |
| 2 units against 2 enemies, 3,797 ticks | 4 ms | | 210 |

- Plan with 3. With `ReplaysAtOnce` 2, one server checks at least 6 dear finishes a second. A player needs at least four minutes for such a fight.
- The width of a body costs nothing. Units on auto make a tick dearer (7.6 microseconds against 5.0) and the fight shorter.
- The balance tool's count (`Work.cs`) says 156 ms for this fight where the clock said 122, and 213 where it said 326: good for the size, not for the
  millisecond. Its limit is 8,600 for the dearest tick. This fight has 59,494 there and 7,277 on average, so no stage that passes the
  tool comes near its peaks, and one that stayed at the limit for all ten minutes would cost about a third more than this one.
- **For whoever makes content:** the number of effects that are active at once decides. When the same units had stacking effects of 30
  seconds on a basic attack that hits everybody, one replay took 35 seconds (on our busy machine, a Debug build; the fight above takes 0.6 there). That is
  over `ReplaySeconds`, so nobody could win such a stage. Each new stage should be measured like this before it goes live.

## What is plugged in

`Seams.cs` says what a battle needs, `Plugs.cs` passes it on to the feature that has the rules. A rule in there would be in the wrong
place. There is no stand-in: a server in which one is missing does not start (`Seams.NeedAll`).

| Seam | Plugged in | What it asks |
|---|---|---|
| `IStageGate` | `StageEntry` of Progress/ | is the stage open, today, and in an event that is on; may players know of it |
| `IStageDrops.NeedOdds` | `LootDrops` | `DropBook`: can the drops be shown and rolled. If not: `not_found`, and a critical line in the log |
| `IUnitNumbers`, `IItemNumbers` | `GrowthNumbers`, `EquipmentNumbers` | the books of the two screens, so the numbers are the same |
| `IStageCost` | `EnergyCost` | `IPlayerEnergy`, then `EventEarnings.BeginAsync` with what was really paid. `EnergyUse.Story` where Progress/ says that the stage is of the story, else `Battle` |
| `IStageDrops.RollAsync` | `LootDrops` | `StageLooter`, and `StageXpOf` for the XP of the units |
| `IWinReport`, any number of them | `EventWins`, and `StageWins` of Progress/ | what the event promised at the start; the win, the goals, and the missions |

**A start**, in this order, all in one change: an older battle that is too late is closed, the door, the odds, the team and its numbers,
the seed, the energy, the event, the row. Whatever refuses takes back all of it, also the closing.

**A win:** the end in the row, the drops, the XP, the reports, all gifts in one list, and last the XP for the rank of the player (`Ranks/README.md`). If one of them fails, everything is taken
back and the battle is still open. The XP comes before the reports, because a unit that reaches its cap can open something.

- What was paid is kept under the token by `IPlayerEnergy`: the stage may be gone when it comes back. It forgets payments after `RequestDays`,
  and refuses to give back what it does not know. `EnergyCost` looks first, so such a battle ends without a refund and locks nobody out.
- `WonBattle.StartedAt` is the time of the start: a daily stage counts for the day on which it began. Missions count for the day of the end.
- `WonBattle.Falls` says how often each unit fell, also when it was revived: for goals like "nobody fell". Time, survivors and continues are
  in `End`.
- A drop that the live config no longer knows is left out and logged, so that it does not keep back the rest.

## From the config

- XP of a stage for the units of the team: `unitXp` of the stage, `BattleTerms.UnitXpOf`. Without it a win gives none.
- In a version without the story no battle begins at all (`progress_closed`).

## Not here

- To continue after a defeat for crystals (spec 17.3). A tap with `Continue` is refused, because the phone could write one for nothing. The
  way to do it: a call of its own takes the crystals and writes the tick into the row of the battle, one change. The server adds the
  `Continue` at that tick when it plays the battle again, and the sim itself sets `BonusGoalsFailed`, which `StageWins` looks at already.
