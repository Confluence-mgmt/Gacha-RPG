# Energy, login rewards and missions

- `EnergyBook`, `LoginBook`, `MissionBook`, `GameCalendar`: the pure rules, no clock and no database. What they decide: ruling R43.
- `DailyRules`: what `energy.json` and `missions.json` say. `From` is the one place that reads them. `DailyBook` puts rules and books together and says it all as the app reads it.
- `DailyService`, `DailyStore`: the calls, and the only SQL that writes the tables of `0007_daily.sql` and `players.rank`.
- For other features: `IPlayerEnergy` and `IMissionReports`, both always inside your own change (see `server/README.md`). Await them, one after the other.

## Energy

```csharp
public sealed class BattleService(ChangeHandler changes, IPlayerEnergy energy, ...) : ...
    var paid = await energy.SpendAsync(change, battleId, EnergyUse.Story, stage.Energy); // or "daily_not_enough_energy", and nothing happened
    return new StartBattleReply { Energy = paid.Now, ... };
```

| To do | Call |
|---|---|
| Start a fight | `SpendAsync` with an id that the server made for it, the kind and the cost of the stage. It knows the free first week, and that joining a room is free |
| A lost room, a battle that was given up | `GiveBackAsync` with the same id. It gives what was really paid, also 0, and only the first time. Later ones get 0 and are no error |
| The same from a background job | `GiveBackFromJobAsync(host, room, stop)`, once for each room |
| A new rank | `RankUpAsync`. It writes `players.rank` and fills up. Never write the rank yourself |

- It is always the energy of the player of this change. So the host of a room gets it back in a change of the host, also when somebody else's call or a job ends the room.
- **A job of your own that ends rooms** and does more than that needs the id of the room in its name: `RunForJobAsync($"Rooms.End.{room}", day, host, ...)`. With the name `"Rooms.End"` the second room of that host on that day is not run at all, and the answer is that of the first one: it says that energy came back, and none did.
- Whether a fight may give back at all is yours to know (ruling R47): one that was given up, and a room that failed. Not one that was won, or fought and lost.
- **At most one solo battle and one room of a player may be open at a time**, and whoever starts them sees to that. It comes back above the cap too, because it was paid before. With many open ones a player could store energy that way.
- **A fight is over within `Game:RequestDays` (7 days).** One row of `energy_payments` is about 80 bytes, and 50 more in its key. Each new fight deletes those of the player that are older, so a week of fights is the most that stays, about 90 kB at 100 a day. Nothing can come back twice through that at any age: without its row a fight gives `not_found`. The time is that of the request ids, so the row also outlives every repeat. The hourly job for old request ids is not needed for it.
- One id is paid once. Paying it again is a fault of ours: the call fails and nothing changes.

## Missions

```csharp
await missions.ReportAsync(change, MissionKinds.StageWon);
await missions.ReportAsync(change, MissionKinds.StageWon, at: battle.EndedAt); // it was won before the day changed, and told after it
```

- Say it once for each thing that happened, whether a mission waits for it or not. Without one nothing is read or written.
- A repeated request does not run the change again, so nothing counts twice. There is no list of events that were counted.
- `at` is a time of the server, never one that the phone sent.
- A new kind is a line in `MissionKinds`. Then missions of the config may use it.
- A mission can be there every day, every week, or once for each account. `Mission.ForList` rewards a whole list of the last sort and names its members. Its goal is how many of them are not retired; every claimed one counts, also when it was retired afterwards. It is worked out from what is claimed, so a list that is added later counts what was done before. Without a good list the server does not start.
- Another feature that wants to know of every claimed reward registers an `IMissionClaims`: the pass gets its points that way.
- **Never delete a mission from the config:** say that it is retired. Taken out by mistake it answers `not_found`, and its progress is still there when it comes back.

## What could go wrong

| What | What holds |
|---|---|
| Two claims, purchases or battles at one moment | The player's lock. Everything is read under it, the time too, so a call that waited over the change of the day belongs to the new day |
| A repeat after a lost answer | The first answer, as everywhere |
| A mission is claimed twice through a mistake in the rules | `AND claimed_at IS NULL`, and one row for each mission and day |
| The clock of a server is wrong | More than `Game:MostSecondsApart` ahead of the database or behind it: nothing is saved, the app gets `try_again`, and the log has a critical line. Ahead, players would be locked out until that time has come. Behind, days that are over would open again, and energy would come back twice |
| The start of the day or the week is moved in the config | The day or week of now can open once more, with its refills, login reward and missions. Only with maintenance |
| Another price for a refill than the one on the screen | `daily_offer_changed`. The app sends back what it was shown |
| A full box | Equipment goes to the mail. Crystals of a reward are free ones |
| A reward or price that the config does not know | The server does not start. A unit cannot be a reward, because it needs Luck: give a ticket |

The app calls `Open` once after each `Login`: it saves the energy with the numbers of now. Without it a new speed or cap counts only from the next battle or refill, and nothing is lost.

How others do it: PlayFab keeps energy as a virtual currency with a recharge rate and a recharge maximum, worked out by the server from the time (learn.microsoft.com/xbox/playfab/economy-monetization/economy/tutorials/currencies). Above the maximum it does not grow, as here.
