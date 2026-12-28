# Raid rooms

Up to four players, one boss (spec 13.1, 13.4). A room lives in the memory of one server. What must outlive that server stands in the database: who paid
for which fight, how it ended, and who still gets something for it.

| Class | Is |
|---|---|
| `RaidRooms` | The one place that knows all rooms: open, find by code, and one room at most for each player (ruling R47) |
| `RaidRoom` | One room: seats, host, who brings which units, ready, countdown, fight, results, again |
| `RaidFight` | The fight: the real `Game.Sim`, the door for taps, auto for whoever is away, the log |
| `RoomRules` | All numbers, and the two rules that are only sums: units for each player, share of the rewards |
| `RoomCode` | The six characters |
| **Around them** | |
| `RoomHub` | The connection. Says who asks, nothing else |
| `RoomPhone` | One connection: its queue, its flood limit, how it is ended |
| `PhoneLine` | What is heard of a connection, for the hubs of rooms and of the line of `Matching/`: the time limit for silence |
| `RoomKeeper` | All live rooms and phones, the door, and the work for the database beside the loop |
| `LiveRoom` | One room with its phones: plays the ticks, tells everybody. Holds only its own gate, waits for nothing |
| `RoomDoor` | Who may be together: age, blocks, friends, guild. Which raids are open, and for whom |
| `RoomsOfGuild` | The list of open rooms on the page of a guild |
| `RoomsOfFriends` | The open room of each friend, for the list of friends: only `RoomKind.Friends`, only of the host, and only if the one who looks could sit down |
| `Praises` | What each player did best |
| `RoomSeams.cs` | What other features can bring: the door of the stages, raids of their own |
| `RoomSwitch.cs` | Whether the admin page has switched it off |
| `RoomStarter`, `RoomEnder` | The changes: pay and begin, end, give the rewards |
| `RoomStore` | All SQL for `room_fights` and `room_fighters` (0008, 0023) |
| `RoomJob` | Says that the fights are alive, saves their ends, closes phones whose session is over, finishes what a dead server left behind |
| `RoomTerms`, `RoomSettings` | Numbers of the game (for `/config`), and what this server can bear (section `Rooms` of the settings) |

The first group is pure rules: no network, no database, no clock. A request gives `null`, or a code of `RoomsErrorCodes`, and then nothing changed.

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
- Locks: `RaidRooms` and the `Gate` of a room are never held together, so a room that hangs stops nobody else. After every step that can end a seat:
  `RaidRooms.Tidy`, outside the gate.

| The connection is lost | What happens |
|---|---|
| Lobby, results | Not ready any more. The seat waits `HoldSeatMs`, in the results counted from the end of the fight |
| Countdown | It goes on. Pulling the plug must not be a way to spoil it |
| Starting, fighting | The seat waits to the end. Auto takes over `AutoAfterMs` after the loss, coming back brings the old settings back |

A phone that hangs up is lost at that moment. **One that falls silent** has two limits (T-088), and they ask two different questions:

- **Does the app still run?** For auto, and for the groups of `Matching/`. Only what the app itself says counts (`RoomPhone.HeardAt`): a request, or its answer to whichever question of the server, however late. In Unity the
  answer waits for the main thread, on which the app has connected.
- **Is the line alive?** For the connection. Every message counts (`RoomPhone.LineAt`), also the beat that MagicOnion's client sends by itself from another thread. It goes on when the app stands still in the background,
  so if it counted for auto, auto would go off with each beat and on again 3 seconds later. An app that asks with a time limit of its own (`WithClientHeartbeatTimeout`) ends the connection itself when it stands still for longer than that.

| Nothing for | What happens |
|---|---|
| 3 s from the app (`AutoAfterMs`, but never less than two `HeartbeatMs`) | In a fight auto takes over (13.4), and all see that (`RoomSeat.Here`). The connection and the seat stay. In the line of `Matching/` it is put into no group and keeps its place |
| Heard again | It gets all that it has missed over the same connection, and its units back before its next tap counts |
| 10 s, not even from the line (`PhoneSilentMs`) | The connection is ended, as it also is when the player comes with another phone. Then auto counts from the app and the seat from the line, so it is lost since the last message: free 60 s after it in the lobby (`HoldSeatMs`), in the results 60 s after the end of the fight. `RoomPhone` goes at once. What is left of the network connection is Kestrel's, which asks after 30 s and closes it 20 s later (`ConnectionLimits`) |

The session is looked at every `JobSeconds`: a
new login or its 24 hours end a live connection too, with `not_logged_in`, and the fight goes on as after a hang-up.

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
older than `MostLagMs` is `rooms_input_late`, one that has not been played is `rooms_input_ahead`. A tap that is late did nothing: the app
offers it again with the tick that it sees now, if the button still makes sense. This is deterministic lockstep with the server as
the clock: phones get inputs, not states, and compare the hash. Each tap has an id, so one that is sent again after a hole in the network counts once.

- A phone that comes back gets setup, seed and log, plays them and is there. Ten minutes are 18,000 ticks.
- The auto takeover is made of `SetAuto` inputs in the same log. So phones need no second way to learn of it, and a replay is the same.
- A flood: `InputsPerSecond` for each player, counted in ticks. The rest is refused and is not in the log, so it costs the others nothing.
- What the seed gives away: every phone needs it to show the same fight, so a changed app can work out the next critical hits, orbs and skills of the
  boss, and tap at the best moment. It cannot change any of them: the server plays only taps, and only for one's own units.

## The loop

One `LogicLooperPool`, half of the cores, 30 rounds a second. Each room is one action on one of its threads.

- A round plays the ticks that are due by the clock, five at most. After a pause of the server a fight goes on where it was: nobody could tap in a race. Nor does a pause of more than a second count as silence of the phones, for auto: the server did not listen. (The 10 seconds of the
  connection do run on: a server that stands still for longer than that can still lose phones.)
- No database and no waiting in it. `Frame` returns what there is to do (`RoomWork`), and `RoomKeeper` does it on another thread and tells the room.
- What `Frame` has found to do is never lost, also when a phone cannot be told: that phone is cut off, comes back and gets everything.
- A room that throws cancels its fight, closes, and is said once in the log. One whose ticks take longer than `MostTickMs` on average is cancelled too. A
  tick that never returns cannot be stopped: C# has no way to end a thread. The sim has limits against that (T-042).
- A new room is refused with `rooms_server_full` past `Loops` x `RoomsPerLoop`, and while a round takes longer than `BusyFromMs`. Open rooms go on.
- Phones hear of the ticks ten times a second and at once of every input, and get a hash once a second.

## Praise

"The result screen praises one thing each player did best" (13.2). `RaidFight` counts for each seat, out of the events of the sim: damage, healing, break bars, blows taken for others, links of the Arts
Chain, health lost. `Praises` gives each player one of them: the one of which their part of the whole team's work is the largest, and not one that somebody did better, as long as there is another. No number of balance.
Whoever left gets none, a borrowed unit none, a cancelled fight has none. It is saved with the end (0048), so it is the same for all, also in `GetLastRoomFight`.

## Energy and rewards

| Step | One change of | What is in it |
|---|---|---|
| `Rooms.Start.<fight>` | The host | Stage gate, the raid's own `BeginAsync`, energy, `EventEarnings.BeginAsync` for everybody in the room, `room_fights` with team, seed and config, all `room_fighters` as "fighting", who is in which guild |
| The end | Nobody: `RoomJob.EndAsync` | How it ended, who is owed something, and the damage of each seat (`RaidFight.DamageOf`) and its praise. Then each `IRoomEnds`, such as the best damage of a week: if one fails, only its own part is undone and logged |
| `Rooms.Back.<fight>` | The host | The energy back if it was not won, and how much that really was |
| `Rooms.Win.<fight>` | Each player, for themselves | Drops, placed by `AutoSeller` of `Selling/` with the choice of this player, currency of events, missions, the XP of their own units (`stages.unitXp`, half and rounded down for a halved win, R50), rank XP (`IPlayerRanks`, for all the energy of the stage, half for a halved win), the guild's goal, the raid's own `WonAsync`, the first battle with somebody, "paid". From the saved row only, never from the memory of the room |

- **Nobody waits for somebody else's change.** The end is about everybody, so it is in no player's change: the host could make that one fail, or delete the account.
  The energy and each reward are steps of their own, side by side.
- Whoever deletes the account in the middle of it is owed nothing any more, and holds up nobody. `room_fights` stays for the others until it is old, without a name.
- **Currency of events** (R57): promised to everybody when the energy is taken, for all the energy of the stage, also to guests. It comes in one list with the drops, and a halved win halves it, rounded
  down (R50). If the event or the game goes off after `RoomSwitch` has looked, `EventEarnings` refuses, and the room does what it does for any switch.
- A raid whose drops nobody could roll or show does not start (`rooms_raid_closed`, and a critical line).
- An account that is deleted while a room starts: the start holds the logins of the guests (`FOR KEY SHARE`), so either it finds nobody and does not begin, or the deletion waits and takes the new rows too.
- Energy that cannot come back (the payment is too old or not there any more, or it would be more than anybody can hold) is one critical line, and `EnergyBack` is 0.
- What fails is tried again after a minute and then ever more rarely. `RoomJob` goes through all that is due, bite by bite, so failures never stand before the others.
- A win moves the guild's goal on (13.6) for each member who did something in the fight. The table of the guild counts a fight once, whoever reports it.

- The server says every `JobSeconds` that its fights are alive, in a round of its own, so that much work after an outage does not hold it up. After `SilentSeconds` without that any other server cancels the fight, and the energy goes
  back. A server never judges a fight that it plays itself, and it judges
  those of others only after its own signs of life got through for `SilentSeconds` without a gap: after an outage of the database all rows look old, and the first server that is back must not cancel the fights of the rest.
  A server that has just started waits as long. What is owed for `SilentSeconds` is paid by any server too. Each step works once, whoever does it.
- The end is told to the players after it is saved. If the database is away the room waits, and a win stays a win.
- The energy comes back after every fight that was not won: "Failure costs nothing" (13.1). A cancelled one gives nobody a reward.
- "Nobody is in two fights" is an index in the database, because two servers know nothing of each other's rooms: `rooms_somebody_busy`.
- Idle players (R50): `Acted` is saved with the end. The day is that of the end of the fight. A lost fight counts for nothing.
- A phone that was away asks `IRoomService.GetLastRoomFight`.

## Who meets whom

- **Age (18.4):** playing with others needs `Feature.CoopWithStrangers`, with each person in the room, whatever kind it is: in a room for friends sit people too who
  are no friends of each other. Alone in one's own room nobody is asked. One's own reason is told, before the room is looked for; the reason of somebody else looks like
  a wrong code. Before each fight everybody is asked again. Stickers and phrases need `Feature.ChatSigns`: whoever may not see them does not, and nobody hears of it.
- A block works in both directions and against everybody in the room. The answer is that of a code that nobody has, after the same number of questions to
  the database. If the block comes when both sit there already, the later one is put out at the start, and it looks as if the host had done it.
- `RoomKind.Friends`: only friends of the host, by `JoinRoomRequest.Friend` (the entry in one's own list) or by code. `RoomKind.Guild`:
  for the guild that the host is in when the room is opened, while both are still in it. Its page lists these rooms, but none in which the member could not sit down: so a
  room with somebody who blocks you is just not there. The list knows only the rooms of this server. `RoomKind.Public`: only for a group of
  `Matching/`, which opens it by `RoomGroups.cs`. Nobody can open one or come in with its code.
- Host and guests need co-op unlocked, and the Giant Bosses for a raid with a boss: `IRoomGate`, which is `Progress/StageEntry`. Asked when a room is opened, a raid is chosen
  and somebody sits down, and at the start for all. Nobody needs to have won a certain stage. The door of `Battles/` stays shut for every raid.
- The others are a number of the seat, the tag that friends show (`FriendReplies.Tag`) and the name if they have one (`PlayerNames/`; `RoomJob` looks again in each round, so one that was taken away goes from the screens). No player id, no unit id and no Luck of somebody else.
- After `WrongCodes` wrong codes in `WrongCodesSeconds` no code works for that player, not even a right one.

## For other features

- **A raid with rules or rewards of its own** (T-061): register an `IRoomRaids` with `AddScoped`. It says which raids are its own, who may play them, which rules go into the
  `BattleSetup` before the fingerprint is taken, and it writes in the change of the start and in that of each winner. What it gives stands in `RoomReward.Raid`, and the
  names of its rules in `RoomFightInfo.Rules`. A raid with an enemy of the kind `weekly_raid` that nobody claims is closed.
- **Switches** of the admin page: `RoomSwitch` asks for maintenance, "Rooms", "WeeklyRaid" for a raid of that kind, and the event of the stage, when a room is opened, when it gets another raid, and in the change
  that takes the energy, because neither a hub nor a job goes through `SwitchGate`. Switched off in between: nobody pays, the room stays, and all read the text. Everything
  else stays open: whoever lost the connection comes back, and what has begun is played to its end and paid. Each hub method says so with `[Switch]`.

## Several servers, and updates

A room lives on one server, and only that one can let somebody in. **Today there is one server, and that is enough for this.** With more of them
(T-009) a phone has to reach the right one, before it connects:

1. Every server gets an address of its own, and writes "code, player, address" into a shared table when a room opens or somebody sits down. A row
   without a sign of life for `SilentSeconds` counts for nothing.
2. A unary call "where is this code, or my room" answers with the address. It has to ask the same questions about blocks as the door does.
3. A code must then be unique for all servers: its first character can name the server.

Until then a load balancer must send all players to one server. Fights are safe with several servers already; only the way to the room is missing.

**Restart for an update:** the server takes no new rooms or phones, cancels every fight, gives the energy back, tells each phone `rooms_server_stops` and
stops when that is saved, after `StopSeconds` at most. Better for players: take the old server out of the load balancer first and stop it ten minutes later,
when the last fight is over. That is for T-009. A phone with another version of the sim (`update_needed`), another `RoomsVersion` or another config hash cannot open a room or join one, not even its own, and is told which of the three it is. So everybody in a room plays by the same rules.

One server has one config from start to end. If that changes one day, `RoomTerms` and `RoomRules` have to be made for each new room.

## Where it was looked up

| What | How | Source |
|---|---|---|
| State outside the connection | A hub method only finds the room and calls it ("Hub-Context pattern"). The room lives on when the phone is gone | MagicOnion 7.12.0, `docs/docs/best-practices/hub-context-pattern.md` |
| A slow phone holds up nobody | Sending only puts into a queue. Past 1,024 messages or 16 MB MagicOnion ends that connection | `MagicOnionOptions.cs`, `ServiceContext.Streaming.cs` |
| A dead phone is noticed | `[Heartbeat]` only asks, every `HeartbeatMs`. MagicOnion could also give up, but it takes only the answer to the newest question: a line with a steady 1.5 s would be cut for ever. So its limit is off, and `PhoneLine` listens before it | `Hubs/Internal/StreamingHubHeartbeatManager.cs`, "Ack" |
| Whose word it is | The first two bytes: an array of 4 with 0x7e is the client's own beat, with 0x7f its answer. `PhoneLine` finds them by the name "Memory" in a type that MagicOnion keeps to itself: a new version can change that, then `BadLineTests` is red | `StreamingHubMessageWriter.cs`, `StreamingHubServerMessageReader.cs`, `StreamingHubClientHeartbeatManager.cs`, 7.12.0 |
| Listening before MagicOnion | A gRPC interceptor wraps the stream of messages, and each read has its time limit | learn.microsoft.com/aspnet/core/grpc/interceptors, `CancellationTokenSource.CancelAfter` |
| How long a phone may be silent | See below | |
| Messages for a method that is not there | They are answered before any filter and with no place to hook in, so `RoomPhone` cannot count them. Each was one line in the log: `MagicOnion` is on `Warning` in `appsettings.json`, keep it there | `src/MagicOnion.Server/Hubs/StreamingHub.cs` |
| Requests of one phone | One after the other, from a queue of 10. An exception is logged as an error, a `ReturnStatusException` is not | `src/MagicOnion.Server/Hubs/StreamingHub.cs` |
| Disconnect | `OnDisconnected` runs after a crash of the app too | `docs/docs/streaminghub/server-events.md` |
| No multicast groups | Every phone gets its own `RoomInfo` and `RoomFightInfo`, and somebody has to know who is there anyway | `docs/docs/streaminghub/group-application-managed.md` |
| The loop | `LogicLooperPool`, `ShutdownAsync` when the server stops; tests use `ManualLogicLooperPool`. One looper is one thread | LogicLooper 1.7.0, `README.md`, `LogicLooper.cs` |
| 30 ticks a second | Never one tick for each round: a looper waits whole milliseconds and runs a little too fast. The clock says what is due | `LogicLooper.cs`: `_targetFrameTimeMilliseconds` is an `int` |

**Ten seconds** is what others take, or less than they do. All ask much more often than they give up:

| Who | Asks every | Gives up after | Source |
|---|---|---|---|
| Mirror (kcp2k) | 1 s | 10 s | `PING_INTERVAL`, `DEFAULT_TIMEOUT` in github.com/MirrorNetworking/Mirror, `Assets/Mirror/Transports/KCP/kcp2k/highlevel/KcpPeer.cs` |
| Unity Transport | 0.5 s | 30 s | `HeartbeatTimeoutMS`, `DisconnectTimeoutMS` in docs.unity3d.com/Packages/com.unity.transport@2.0/api/Unity.Networking.Transport.NetworkParameterConstants.html |
| SignalR | 15 s | 30 s | `KeepAliveInterval`, `ClientTimeoutInterval` in learn.microsoft.com/aspnet/core/signalr/configuration |

Longer would cost the others little, since auto plays after 3 s anyway. But a phone that comes back over a new network (from Wi-Fi to mobile) needs a new connection in any case, and TCP waits longer and longer before it tries again: after
a hole of 10 s the next try can be 6 s and more away (RFC 6298, 5.5), so a new connection is quicker by then.

**What it brought.** The bots of T-051 on 26 and 27 December 2026, seed 51, every line with 4 to 5% loss (their plan has 0 to 5%, changed in a copy): 60 rooms at once with 192 phones, four to six minutes, on 4 cores that
others used 1.4 to 3.7 of.

| | Broken connections | In minutes of all phones | Auto because of a hole, connection kept |
|---|---|---|---|
| Before (2 s from the first question without an answer) | **13** | 296 | - |
| Now | **0** | 299 | 9 |

Before is one run. Now is the last of four whole ones, and the only one with the server and the judge as they are. The three before it, with older states of this change, had 0 in 301, 309 and 313 minutes. The first of them was red for
the judge: it called 16 switches of auto faults that were none, and `tools/roombots/README.md` says what a hole is since then. One more run was stopped before its end and says nothing.

All rooms finished in each whole run, with one truth in all. A connection that ends after 10 seconds came in neither run, so what that costs is not measured here.

`FaultFilter` and the limit of calls per second of `Hosting/` see only the connecting, not each message of a hub. `RoomFaultFilter` and `RoomPhone.MayAsk` do that here.

## Numbers

`RoomTerms.From` is the one place that reads them, from `rooms.json`. `Units` is `combat.battle.unitsPerParty`. The values of the spec, and ours where it is silent:

| Number | Value | From |
|---|---|---|
| `CountdownMs`, `AutoAfterMs` | 3,000 | 13.1, 13.4 |
| `Phrases` | 18: 12 stickers, 6 phrases | 13.1 |
| `IdleWinsInFull`, `IdleShareBp` | 3 a day, then 5,000 | 13.4 |
| `ArtsChainMs`, `ArtsChainStepBp`, `ArtsChainMostBp` | 3,000, 1,000, 3,000 | 13.2. When `RulesFromConfig` brings its own, those count |
| `HoldSeatMs` 60,000, `IdleMs` 900,000, `PhraseEveryMs` 1,000 | | Ours |
| `LeavesPerRoom` | 2 | Review of T-050 |
| `MostLagMs` 1,000, `InputsPerSecond` 5, `InputsAtOnce` 10 | | Ours: nobody taps faster for long |

**Rooms on one core** (`RoomCostTests`, 2026-12-25, Release build on this shared machine, CPU time; the room with four phones, ticks, hashes and messages, but
without the network):

| Fight | A tick, whole fight | A tick, dearest ten seconds | Rooms on half of a core |
|---|---|---|---|
| Small raid | 26 µs | 60 µs | 650, or 280 if all are in their dearest seconds |
| `WorstFight` of T-052 | 78 µs | 169 µs | 210, or 100 |

So `RoomsPerLoop` is 150: with nothing but the worst fight, all in their dearest seconds, a round takes 25 of its 33 ms. Before that `BusyFromMs` closes the
door. What sending costs is not in it; T-051 measures the whole.

## Tests

`BadLineTests` turns two clocks, that of the rooms and that of the questions (`RoomKnobs.Beats`), and has a tunnel between phone and server.

`RoomServer` has its own clock and loop: nothing in a room moves until a test says `PassAsync`, which then waits until every phone has shown it. So the speed of
the machine never decides what a phone sees. Real time is only how long a test waits for the network or the database before it gives up. Two exceptions:
`TheRealLoopPlays` (the real threads, with the clock of the test) and `RoomCostTests` (measures, with a wide limit).
