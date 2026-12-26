# The rank of a player

A won battle or room gives rank XP, enough XP gives the next rank, and that fills the energy and opens features. Rulings R56 (how much), R50 (half), R57 (free battles).

- `RankBook`: the pure rules, no clock and no database. The numbers: `config/player_ranks.json`, explained in `config/README.md` under "Player ranks".
- `PlayerRanks`: `IPlayerRanks.EarnAsync`, the one way to XP and to a higher rank. `RankStore`: the only SQL that writes `rank_xp`.
- `RanksService`: `GetRank`, for the app. The replies of a battle and a room bring `RankEarned`.

## In a change that pays a win

```csharp
var earned = await ranks.EarnAsync(change, energyThatCounts, shareBp); // IPlayerRanks ranks, in the constructor
```

In this order: the XP is added, all ranks that it is enough for are given at once through `IPlayerEnergy.RankUpAsync` (it alone writes `players.rank`), and
`IPlayerUnlocks.SettleAsync` writes down what they open. The answer goes into the reply as it is. Without a new rank it is one read and one write.

- **It counts every time it is called.** That a win is paid once is for the caller: its fight ends once, and a repeated request does not run the change again.
- After any error in it the whole change is undone, also when the caller catches it.
- A lost battle, one that was given up, the Arena and a mail do not call it.

**What energy counts is for the caller to know** (R57), because only that one knows what was paid and whether it was won before:

| | `energyThatCounts` | `shareBp` |
|---|---|---|
| A battle, the first win of its stage | `stage.Energy`, also when it was free | all |
| A battle in a stage that was won before | what was really paid: 0 in the free first days | all |
| A room, for each player | `stage.Energy`, for host and guests | what the room takes for the drops (R50) |

`stage` is always that of the config that the fight began with. The XP for it and the table are those of now.

## The lines that are still missing (second part of T-075)

**Battles/, `BattleService.FinishBattle`**, after `rewards.GiveAsync(...)`: by then `StageWins` has written the win down, so the first win can be told
apart, and what the win and the new rank open together is found.

```csharp
var wonBefore = await StageWinsBefore.AskAsync(change, battle.Stage); // one place, see below
reply.Rank = await ranks.EarnAsync(change, wonBefore ? battle.Paid : stage.Energy); // [Key(6)] public RankEarned? Rank. stage: the one that goes into WonBattle
reply.FreeAgain = wonBefore && battle.Paid < stage.Energy; // [Key(7)] public bool FreeAgain
```

- **One decision for rank XP and event currency.** Today the question stands inside the SQL of `EventEarnings.WonAsync` (53720d4): `EXISTS (SELECT FROM progress_stages WHERE
  player_id = @me AND stage = ... AND won_at <> now())`. It moves into one method that both ask, in `Progress/`, which owns that table. `now()` is the start of this change, so the win
  that was written down a moment ago does not count.
- **`FreeAgain` says why there was neither rank XP nor event currency**, for the results screen. It is about both, so it stands in the reply of the battle and not in `RankEarned`.
  With 0 energy `EarnAsync` is no fault: it gives `Gained` 0 and the rank as it is, so the bar can be drawn all the same.
- Stages that are not of the story or daily have no row there. They are never free, so both sides are the same number. A free story stage whose win `StageWins` could not write down
  (its log says so as an error) counts as a first win each time, for both.

**Rooms/, `RoomEnder.PayAsync`**, in `if (won)`, after the two `missions.ReportAsync` and before `guild.WonAsync`, because rows that many players share are locked last:

```csharp
reward.Rank = await ranks.EarnAsync(change, config!.Tables.StageTable.FindById(saved.Stage).Energy, share); // [Key(6)] public RankEarned? Rank in RoomReward
```

`share` is there already. Whoever left is owed nothing and does not get here.

**The validator**, when the unlocks are in the config: that no `rank` of an unlock is after the last one. Until then the server says so when it starts.

## What could go wrong

| What | What holds |
|---|---|
| Two wins at one moment | The player's lock |
| A repeat | The first answer, as everywhere |
| XP for several ranks | All at once. The energy is filled once, to the cap of the last of them, and what is above the cap stays |
| The last rank | XP goes on adding up, without a refill. If a later version has more ranks, it counts with the next win |
| Another table goes live | Nobody loses a rank or XP. Is the XP enough for the next rank now, the next win brings it |
| Players from before | No row in `rank_xp` is 0 XP, at the rank they have |

## Where it comes from

| What | Source |
|---|---|
| The way gets longer with each rank, quickly at first and slowly at the end | Pokemon Rumble Rush, whole table to rank 50: 20, 30, 50, 50, ... 6,000 XP a rank (serebii.net/rumblerush/ranks.shtml). |
| A new rank fills the energy | Pokemon Masters EX: "When you rank up your Player Rank, your Stamina gauge gets refilled" (serebii.net/pokemonmasters/stamina.shtml) |
| No exponential curve, and look at the last rows first. One large reward gives several levels in a loop | ziva.sh/tools/xp-level-curve-calculator |

**Why stretches, and neither a formula nor a row for each rank.** R56 names five days, and no single power curve meets all five: the sum of the XP would
have to grow with rank^2.5 from 10 to 20, rank^2.9 up to 50 and rank^1.9 after that. A row for each rank could, but whoever wants rank 20 a day later has to change five rows that fit each other, and 50 of them at the end. With stretches it is
one line for each day that the ruling names, and changing one leaves the others alone.

**Why XP since the last rank, and not the sum of all.** The page above advises the sum, because then a new curve breaks nothing that is saved. There the level is worked
out from the sum. Here the rank is saved by itself (features and energy hang on it) and must never fall. With the sum, a longer way would leave a player below the beginning of the
own rank. This way a new table needs no repair at all.
