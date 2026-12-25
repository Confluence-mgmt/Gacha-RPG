# Raid rooms

Up to four players, one boss (spec 13.1, 13.4). **Here now: the rules, pure C#, no network, no database, no clock.** The live connection, the
loop and the storage are the second part of T-050, see the end.

| Class | Is |
|---|---|
| `RaidRooms` | The one place that knows all rooms: open, find by code, and one room at most for each player (ruling R47) |
| `RaidRoom` | One room: seats, host, who brings which units, ready, countdown, fight, results, again |
| `RaidFight` | The fight: the real `Game.Sim`, the door for taps, auto for whoever is away, the log |
| `RaidParty` | The units of an order with their seats, for `SetupFromConfig.Make` |
| `RoomRules` | All numbers, and the two rules that are only sums: units for each player, share of the rewards |
| `RoomCode` | The six characters |

A request gives `null`, or a code of `RoomsErrorCodes`, and then nothing changed.

## How a room goes

`Lobby` → everybody ready → `Countdown` → `Starting` (load units, take energy) → `Fighting` → `Results` → `Again` → `Lobby`. `Closed` when empty or forgotten.

- The caller calls `Advance(now)` often. When the phase is `Starting` it takes `Order`, does the slow work without holding the gate, and says
  `Began` with the new `RaidFight`, or `DidNotBegin`, each with the id of the fight. An answer for another fight does nothing.
- While it fights the caller only plays the ticks of `room.Fight`. Everything of players goes through the room (`Offer`, `Lost`, `Join`, `Leave`), which
  tells the fight. Whoever was lost or left before the first tick is that in the fight too, and the time away counts.
- When `Fight.IsOver`: read `IsWon`, `HasLeft`, `Acted` and `Order` first, then say `Ended`, which forgets both. `Seat.Left` is not about rewards.
- Every request but `Join` names its connection. Only the newest one that is still there has a say: else `rooms_other_phone`, or `rooms_not_in_room`.
- `Order` is fixed when the countdown ends: boss, payer, units. Whatever happens later does not change it.
- "Ready" carries the `Version` that the player saw. If boss, host or people changed since, it is refused with `rooms_changed`: else a host could
  leave at the right moment, and the guest would be the host, start alone and pay.
- The host is who chooses and pays the next fight. If the host goes, it is whoever has been there longest and is connected.
- Locks: first `RaidRooms`, then the `Gate` of a room, never the other way. After every step that can end a seat: `RaidRooms.Tidy`, outside the gate.

| The connection is lost | What happens |
|---|---|
| Lobby, results | Not ready any more. The seat waits `HoldSeatMs`, in the results counted from the end of the fight |
| Countdown | It goes on. Pulling the plug must not be a way to spoil it |
| Starting, fighting | The seat waits to the end. Auto takes over `AutoAfterMs` after the loss, coming back brings the old settings back |

| On purpose | What happens |
|---|---|
| Leaves the results | The seat is free |
| Leaves the lobby | The seat is free. After `LeavesPerRoom` times this room is closed to that player: each coming and going clears every "ready" |
| Leaves in the countdown | It stops, and this room is closed to that player: it works once |
| Leaves after the last tick | Nothing is lost, the reward stays |
| Leaves the fight | Auto at once, no reward, no way back. The player is in no other room before this fight is over |
| All leave | The fight ends as not won |
| Is removed by the host | Before the fight only, and cannot come back into this room |

## Taps and ticks

The server is the only one that says in which tick a tap counts: the next one it plays. The phone says which tick it saw, and that is only a check:
older than `MostLagMs` is `rooms_input_late`, one that has not been played is `rooms_input_ahead`. This is deterministic lockstep with the server as
the clock: phones get inputs, not states, and compare the hash. Each tap has an id, so one that is sent again after a hole in the network counts once.

- A phone that comes back gets setup, seed and log, plays them and is there. Ten minutes are 18,000 ticks.
- The auto takeover is made of `SetAuto` inputs in the same log. So phones need no second way to learn of it, and a replay is the same.
- A flood: `InputsPerSecond` for each player, counted in ticks. The rest is refused and is not in the log, so it costs the others nothing.
- What the seed gives away: every phone needs it to show the same fight, so a changed app can work out the next critical hits, orbs and skills of the
  boss, and tap at the best moment. It cannot change any of them: the server plays only taps, and only for one's own units.

## For the second part

Not here yet: the hub with its messages, the loop, migration 0008, all nine `RoomTests`, the version check (its codes are in `RoomsErrorCodes`). What was looked up for it:

| What | How | Source |
|---|---|---|
| State outside the connection | A hub method only finds the room and calls it ("Hub-Context pattern"). The room lives on when the phone is gone | MagicOnion 7.12.0, `docs/docs/best-practices/hub-context-pattern.md` |
| A slow phone holds up nobody | Sending only puts into a queue. Past `StreamingHubResponseQueueMaxLength` (1,024) or `...MaxSize` (16 MB) MagicOnion cuts that connection. Built in | `MagicOnionOptions.cs`, `ServiceContext.Streaming.cs` of 7.12.0 |
| A dead phone is noticed | `[Heartbeat(Interval, Timeout)]` on the hub, off by default. The 3 seconds until auto begin when it is noticed | `docs/docs/streaminghub/heartbeat.md` |
| Groups | Made by us with `IMulticastGroupProvider`, and disposed with the room, else they stay for ever | `docs/docs/streaminghub/group-application-managed.md` |
| Disconnect | `OnDisconnected` runs also after a crash of the app; it must name its connection to `Lost` | `docs/docs/streaminghub/server-events.md` |
| The loop | `LogicLooperPool` as a hosted service, `ShutdownAsync` in `StopAsync`; tests use `ManualLogicLooperPool` | LogicLooper 1.7.0, `README.md`, `samples/LoopHostingApp` |
| 30 ticks a second | Never one tick for each frame: a looper of 30 waits whole milliseconds and so runs a little too fast. Count the ticks that are due by the clock, a few at most at once | LogicLooper 1.7.0, `LogicLooper.cs`: `_targetFrameTimeMilliseconds` is an `int` |

- The filter for faults and the limit of calls per second of `Hosting/` see only the connecting, not each message of a hub. The hub needs both itself,
  and a limit for wrong room codes.
- Seams to others, one method each: units of a player as `PlayerUnit` (T-052), config by hash (T-052), what a win pays (T-052), energy with a refund once for
  each fight id (T-048), the name of a player.
- Energy is paid and the fight is written down in one change, before `Began`. Not won, or the server stops: it goes back. After a crash a job does it for
  every fight that is older than the longest one can last. Its job name holds the id of the room or fight: one name works once for each player and day, and
  a host can have two rooms on one day (ruling R47).
- During a deploy two servers run. Each knows only its own rooms, so the table has to hold "one open fight for each player" too.
- Arts Chain: T-066 makes it in the sim. Nothing to do here but its test.

## Numbers

`RoomRules` has no defaults. `Units` is `combat.battle.unitsPerParty`; **the rest has no key in `/config` yet**. The values of the spec, and ours where it is silent:

| Number | Value | From |
|---|---|---|
| `CountdownMs`, `AutoAfterMs` | 3,000 | 13.1, 13.4 |
| `Phrases` | 18: 12 stickers, 6 phrases | 13.1 |
| `IdleWinsInFull`, `IdleShareBp` | 3 a day, then 5,000 | 13.4 |
| `HoldSeatMs` 60,000, `IdleMs` 900,000, `PhraseEveryMs` 1,000 | | Ours |
| `LeavesPerRoom` | 2 | Review of T-050 |
| `MostLagMs` 1,000, `InputsPerSecond` 5, `InputsAtOnce` 10 | | Ours: nobody taps faster for long |

**Rooms on one core** (2026-12-25, this shared machine, CPU time of a Release build, 1,000 fights in turn, all on auto and each player tapping twice a second):
2.7 µs and 120 bytes a tick for the small raid of the tests, 21 KB for each room. A tick with many effects costs more: `ReplayCostTests` of the sim measured
19 to 45 µs on GitHub's machines. At 30 ticks a second and with half of the core left free that is **370 to 870 rooms**. Sending is not in it; T-051 measures the whole.
