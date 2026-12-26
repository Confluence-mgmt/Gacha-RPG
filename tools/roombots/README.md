# Room bots

Bots play raid rooms over the real hub, each with its own connection and its own `Game.Sim`, like a phone. T-051, spec 19.2 and 13.4. What came out: `REPORT.md`.

    dotnet run -c Release --project tools/roombots/Game.RoomBots -- --rooms 1000 --at-once 300      the thousand, in one flow
    dotnet run -c Release --project tools/roombots/Game.RoomBots -- --seed 51 --room 317            one room of that run again, alone
    dotnet test tools/roombots/Game.RoomBots.Tests                                                  20 rooms with a short fight, as in the check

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

**One truth** has no tolerance, and no room is left out: every hash that the server sends is compared by every phone that is there, and at the end the tick and the hash of every phone
that saw it are those in the database.

**Nothing left over**, when the last room is over and the last seat has run out: no room, no phone, no fight on the server; no fight without an end and no fighter still "fighting" in the
database; after a full collection not one of the rooms, fights and phones is still in the memory of the server, and the heap has grown by less than 2 MB and 10 KB for each room.
Buffers for connections that Kestrel holds ready for the next phones are counted apart, by its own measure: they go up once with the number of phones, and it gives them back in time.

One exception came after the first runs, with its reason: **one room for each loop** may still be in memory. A memory dump (`--hold`, then `gcroot` of `dotnet-dump`) shows what holds it: the thread of
the loop, in a variable of `LogicLooper.RunLoop` that nobody reads any more. The next room that ends takes its place, so there are never more of them than loops, after 20 rooms as after 1,000. It
is allowed for the room only: a phone or a fight that is still there is a fault, and so is a second room.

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
again by its plan, and what it played stands with its seed and its log in `room_fights`.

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

- It does not look at what a room pays: that came to main while this was built. The place for it is `Pay.cs`.
- It does not stop the server in the middle of a fight: `RoomRecoveryTests` does.
- It does not play with the doors of the server closed. `HostFeature.cs` opens two that the config has no keys for yet (T-055): from which age on people play together, and what unlocks a raid. The errors that the
  server writes at its start because of the config are not counted, all later ones are.
- No TLS, no load balancer, no real distance, no phones: all on one machine. Postgres runs without `fsync`.
