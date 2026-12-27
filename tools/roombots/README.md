# Room bots

Bots play raid rooms over the real hub, each with its own connection and its own `Game.Sim`, like a phone. T-051, spec 19.2 and 13.4. What came out: `REPORT.md`.

    dotnet run -c Release --project tools/roombots/Game.RoomBots -- --rooms 1000 --at-once 300      the thousand, in one flow
    dotnet run -c Release --project tools/roombots/Game.RoomBots -- --seed 51 --room 317            one room of that run again, alone
    dotnet test tools/roombots/Game.RoomBots.Tests                                                  the check: 20 rooms with a short fight, half of them won, half lost

Everything it needs it starts and ends itself: a Postgres of its own on a socket (the script of the server's tests) and the server on 127.0.0.1. It needs no other machine and
touches no other database. Put it behind `scripts/turn.sh`. All options: `--help`.

## What the words mean

Written down before the first measurement. The code is `Judge.cs`, and its tests hold each line.

**A room finishes** when all of this is true:

1. its fight began, and the database says that it was won or lost. Cancelled is not finished;
2. every phone that was there at the end heard the same result, and every phone that came back after it learned the same from `GetLastRoomFight`;
3. nobody had to give up on the way: no wait longer than `Patience`, no refusal that an honest app cannot explain to its player.

**Left out of the 95%** are only rooms in which *the plan* lets every player leave on purpose: then there is nobody to fight for (13.4), and the server ends the fight as lost.
The plan is drawn from the seed before the room opens, so nothing that happens in a run can move a room out of the count. These rooms still count for everything below.
A lost fight, a room where everybody loses the connection, a room that the server was too full to open: all in the count.

**One truth** has no tolerance, and no room is left out: every hash that the server sends is compared by every phone that is there. At the end the tick, the hash and *who has won* on the phone's own screen are those
in the database, and so is what each player did there: who left has nothing coming, who tapped has done something.

**Deeds** (13.4, `Deeds.cs`) are judged by the inputs that the server told everybody, and nothing in them may be wrong:

- a tap to which the server said yes comes back once, within a second. Not judged: taps of a phone whose line broke without a plan, and those of the last second before somebody leaves;
- nothing comes that nobody tapped. So a tap that was sent twice with one id counts once (a fifth of all taps are), and one that was refused not at all;
- auto takes over from who lost the connection, 3 seconds after the last sign of life, and at the latest 3 seconds after that. Sooner than 3 seconds after a hang-up it may come in 1 of 10 cases, and once more in a run: the line can have been
  silent before. The rest is for the line and a busy machine. Who comes back finds auto as it was;
- it never takes over sooner than 3 seconds (less 0.2 for the clocks) after the **last message** of the phone that got through, whether it hung up or fell silent. The line knows which that was;
- **auto while the connection is there** (T-088: the server keeps a silent phone for 10 seconds) is right only in a **hole that the line itself saw**: no message reached the server for 2.8 seconds or more, and in that time a packet was
  held up for 0.8 seconds or more because it was lost, two times in a row at least. Not that the line belongs to the lossy kind: `LifeSigns` writes down what it really did. A message is an HTTP/2 DATA frame with something in it: PING
  and WINDOW_UPDATE say nothing to the hub. One hole explains one takeover, of everything that was not on, 2.8 to 6 seconds after the last message; and after the hole everything goes back in one tick, exactly as it was. Without such a
  hole, so on every line without loss, it is a fault. What the player tapped in a hole can be just what auto does there: `Deeds` finds the takeover first, and gives out the taps then.
  Why 2.8 and not 3: the clocks of the line and of the server are 0.2 seconds apart at the most. While the line counted all bytes it was 2.5 and then 2 seconds, and even so a silence of 3.4 seconds with a PING in the middle was none;
  At the most **0.1 for each phone and minute**, and 5 more in the whole run: three losses in a row make a hole of 3 seconds. With 12 messages a second and 0 to 5% loss that is 720 x 0.05^3 / 4 = 0.02 a minute, and five times that is allowed.
  It is the limit that broken connections had before, because it is the same holes. **The check sees none of this**: its 20 rooms have 0 holes as a rule;
- it takes over at once from who leaves: 5 ticks, because the screen may be 3 behind;
- of the taps that nothing kept from counting (2 seconds before the end, a loss or the leaving) **at the most 10% are refused**, and 10 more in the whole run, because one hole in one line takes all taps of that player with it. By the line alone it should be about 1 in 100: two losses in a row make the screen a second old.

**Lines**: for each phone and minute of a fight at the most **0.02 connections** break without a plan, and 2 more in the whole run, for bad luck. The server gives a phone up after 10 seconds of silence, and only five losses in a row make such a
hole: far less than one in a thousand minutes. Until T-088 it was 2 to 3 seconds, and 0.1 and 5 were allowed. The limit is lower now, so that a server that goes back to that is red: it broke 0.04 a minute with 4 to 5% loss. **Only a large run
sees that**, such as 60 rooms with that loss (`server/Game.Server/Rooms/README.md`): the check has 4 minutes, and there such a server breaks 0 or 1. That a silent phone keeps its connection is held by `BadLineTests` of the server.

**Pay** (`Pay.cs`) is read from the database after the run. Who won has drops, rank XP and unit XP, once, and half of it from the fourth win of a day in which they did nothing; who left has nothing; the host paid the energy of the stage
and has it back when the fight was not won. Then the sums over all fights: energy, rank XP and unit XP of each player are what they began with and what these fights say, to the point.

**Nothing left over**, when the last room is over and the last seat has run out: no room, no phone, no fight on the server; no fight without an end and no fighter still "fighting" in the
database; after a full collection not one of the rooms, fights and phones is still in the memory of the server, and the heap has grown by less than 2 MB and 10 KB for each room.
Buffers for connections that Kestrel holds ready for the next phones are counted apart, by its own measure: they go up once with the number of phones, and it gives them back in time.
The heap is judged only when rooms were played before the first look. In the check there are none, the server is cold, and it grows by 2 to 3 MB whatever the rooms do: the check judges the objects.

One exception came after the first runs, with its reason: **one room for each loop** may still be in memory. A memory dump (`--hold`, then `gcroot` of `dotnet-dump`) shows what holds it: the frame of `LogicLooper.RunLoop`, which never
returns, in a place that nobody reads any more. It is allowed for the room only: a phone or a fight that is still there is a fault, and so is a second room. The check has one loop, so that two rooms are too many there.
The same frame can hold more: the old array of the rooms after it has grown, with all rooms in it, 15 once after 20. That is never more than were open at one time, and it does not add up. The host makes the array large before
the first room, so that it never grows with rooms in it.

## What happens in a room

`Plan.cs` draws it from the seed and the number of the room, and from nothing else. The mix is in `Mix`:

| Who | What |
|---|---|
| The room | 4 players in 55% of the rooms, 3 in 20%, 2 in 20%, 1 in 5% |
| Everybody | A line with 10 to 150 ms each way, up to 40 ms of jitter, up to 5% loss |
| 10% | Never touch the screen. Half of the others switch the auto of skills and Arts off and play by hand: on auto a tap would often change nothing |
| 10% | Leave on purpose in the middle, and try to come back, which must fail |
| 30% | Lose the connection, some twice. Half hang up, half just fall silent. 40% are back within the 3 seconds, 45% later (15 seconds at the most), 15% never |
| 5% each | Leave in the lobby; lose the connection in the countdown |

The host is a player like any other, so it leaves and falls out as often. Taps, cuts and leaving are planned for a **tick** of the fight, not for a time of the clock: so they come at the
same place on a slow machine. Not everything can repeat: the seed of the fight itself is drawn by the server, and in which tick a tap arrives is up to the network. A bad room is found
again by its plan. For what was played the plan is not enough, and the database has the seed but not the inputs: so for every room with something wrong the bots write `room-N.json` into `--folder`, with the setup, the seed, all inputs
that each phone was told, and all taps. With `Rulebook.Begin` and the config beside it that is the same fight again.

**Loss** is what TCP makes of it. gRPC runs over TCP, so an app never sees a lost packet, it sees silence and then everything at once. `BadLine.cs` holds the bytes back for the time of a
retransmission, 200 ms and the way there and back, twice that if it is lost again, and everything behind them waits too. The idea of a line that can be made bad from inside the test is that of
[Toxiproxy](https://github.com/Shopify/toxiproxy) (latency, jitter, timeout, reset). Not used itself: it has no seed and no loss, and would be one more program between the two.
`tc netem` would change the network of the whole machine, which others use.

## How it measures

- **The server is a process of its own**, the same `ServerApp` as the real one, with the garbage collector that the real one has. The bots are another one.
- **Before it counts**, as many short rooms are played as will be open at one time, and all seats run out. So compiled code and pools are there, and the heap is compared with that. The check has no time for this.
- **The bots do not measure themselves.** How late ticks are is measured on the threads of the loops, by one more action beside the rooms, and how much work and memory it was is read from the
  kernel (`/proc`). The kernel also says how long the server's threads were ready to run and got no core, which is the fault of the machine and not of the server.
- The bots say how late their own timers were. When that is much, what the phones saw is about the bots. [k6](https://grafana.com/docs/k6/latest/testing-guides/running-large-tests/) and
  [Photon](https://doc.photonengine.com/server/v5/performance/performance-tests) warn of the same: a client that is out of breath makes any server look slow.
- One more phone, the witness, has a perfect line and a process of its own, and asks something ten times a second: so slow answers are the server's or the machine's, not those of a busy bot.
- Taps are sent when the plan says so, without waiting for the answer to the one before. Else a slow server would get fewer of them and look fast
  ([wrk2](https://github.com/giltene/wrk2), "coordinated omission").
- One connection for each player, as in life. One process can have about 28,000 to one address (`ip_local_port_range`), and as many as `ulimit -n` lets it.
- Memory is what is left after a full, compacting collection. What the process holds from the system says little: .NET keeps it for later.

## What it does not do

- It looks at the numbers that a room pays, not at each drop: whether the dice are right is for the tests of `Drops/`. Event currency and missions are not looked at.
- It does not stop the server in the middle of a fight: `RoomRecoveryTests` does.
- It does not play with the doors of the server closed. `HostFeature.cs` opens two that the config had no keys for when the bots were written (T-055 brought them): from which age on people play together, and what unlocks a raid. The errors that the
  server writes at its start because of the config are not counted, all later ones are.
- No TLS, no load balancer, no real distance, no phones: all on one machine. Postgres runs without `fsync`.
