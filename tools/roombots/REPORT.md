# A thousand rooms of bots: what came out

T-051, 26 December 2026. What the words mean, and what the bots do: `README.md`. All runs have seed 51.

## The thousand

    dotnet run -c Release --project tools/roombots/Game.RoomBots -- --rooms 1000 --at-once 300

1,000 rooms with 3,210 phones, never more than 300 rooms at once: that is what the server lets in on 4 cores by its own setting. 684 seconds.

| Done when | Result |
|---|---|
| At least 95% finish | **994 of 996 (99.8%)**. 4 rooms were left out by plan, before they opened: everybody in them leaves on purpose |
| One hash on all sides | **239,938 hashes were the same, not one was different** |
| Nothing stays open | 0 rooms, phones and fights on the server, 0 open fights and 0 fighters in the database. No phone and no fight is still in memory |
| No memory grows | **0.8 MB more** than before the first room. 4 of 7,436 objects are still there: one room for each of the 2 loops, see `README.md` |

The 2 that did not finish are a fault of the bots, repaired after the run: they gave a player to a new room whose old fight was still going (see "Seen on the way", 1).
1,226 times a phone came back into its fight.

## How many rooms one server holds

**There is no planned size.** The spec says "one container and one managed Postgres on AWS" (3.2) and no more. So here is a table for the usual ones. My proposal is 2 vCPU: it is far more than enough for a start.

| Server | Rooms at once by the setting (150 for each loop, one loop for 2 cores) | What the rooms need | Room memory |
|---|---|---|---|
| 1 vCPU | 150 | about a quarter of the core | 31 MB |
| **2 vCPU** | **150** | **about 0.25 of the 2 cores** | **31 MB** |
| 4 vCPU | 300 | about 0.45 of the 4 cores | 62 MB |

The 1 vCPU line is worked out, not measured. The memory is for the rooms alone: the whole process had 296 MB at the most with 150 rooms, 344 to 392 MB with 300. 1 GB is enough for these, 2 GB is comfortable.

- **Rooms per core: about 800 on a full core, 400 on half a core.** Half is what the server itself allows a loop (`BusyFromMs`), because a core that is always full has no time for a bad moment.
- **Memory per room: 207 KB**, with its fight, its log and 2.8 phones, network buffers included. Weighed after a full collection with 300 rooms open.

This is the Giant Boss of the game with a mixed crowd. The dearest fight that we know needs three times as much for a tick (78 against 26 µs, `server/Game.Server/Rooms/README.md`), and up to 169 µs in its dearest
seconds: 150 rooms of those take 25 of the 33 ms of a round. So the 150 of the setting is not too careful, although this crowd would allow more.

### The steps

The server had 2 cores and 1 loop, except in the last two lines. "Later than 66" are rounds that took more than twice their time.

| Rooms at once | Phones | Work of the server for each second of fight | Rounds: 99% / 99.9% / worst | Later than 66 | Finished |
|---|---|---|---|---|---|
| 20 | 58 | 5.4 ms | 36 / 40 / 45 ms | 0.00% | 20 of 20 |
| 50 | 155 | 3.4 ms | 36 / 38 / 43 ms | 0.00% | 50 of 50 |
| 100 | 297 | 2.5 ms | 35 / 38 / 53 ms | 0.00% | 98 of 100 (1) |
| 150 | 442 | 1.9 ms | 37 / 40 / 60 ms | 0.00% | 149 of 149 |
| 300 (2) | 883 | 1.5 ms | 41 / 69 / 339 ms (3) | 0.11% | 299 of 299 |
| 592 (2) | 1,680 | 1.4 ms | 96 / 180 / 369 ms | 2.00% | 597 of 597 |
| 300, 4 cores, the thousand | 869 | 1.5 ms | 45 / 69 / 212 ms | 0.11% | 994 of 996 |
| 821, 4 cores (2) | 1,982 | 1.2 ms | 132 / 461 / 983 ms | 3.66% | 955 of 996 |

(1) The bots gave up when the line broke in the lobby. A real app comes back, and since then the bots do. (2) With `Rooms__RoomsPerLoop` set higher than the server has it. (3) With the pause for the weighing.

The work falls with the number of rooms because the server also does something when it is empty: about 0.05 of a core. What one more room adds is 1.25 ms for each second, from the lines with 20 and 592. That gives the 800.

## What gives out first

1. **The setting.** 150 rooms for each loop, then "rooms_server_full". The players waited and got in. Here the server had more than enough left.
2. **The loop**, with the setting lifted. Near 590 rooms on one loop its rounds took more than 16 ms and the server let nobody in any more. That is as built: the rooms that were open went on, and all finished.
3. **The connections**, at 1,000 rooms with 500 for each loop. Above about 1,800 phones the server lost phones that were there, most of them at once: 17,563 connections broke without a plan, against 122 in
   the thousand above. A phone counts as gone after 2 seconds of silence, all came back at the same time, and each got its whole fight again. 41 rooms never began. It was still one truth in all rooms, and nothing was left over.
   Rooms, memory and database were not the limit: loops at 42%, 773 MB, 0.1 of a core.

**1,000 rooms at once is not proven, and this machine cannot say more about it.** It has 4 cores and other work used 2.5 of them. In that run the threads of the server were ready for 426 seconds in all and got no core, and
the bots' own timers were up to 1.6 seconds late. With a limit of 2 seconds that alone can break connections. So number 3 is where this machine ends, not where the server ends. To know that, the bots need a machine
of their own, and the server too.

## What is not in these numbers

- No TLS and no load balancer. TLS costs the server work for each connection and message.
- Postgres was on the same machine, on a socket and without `fsync`.
- Whatever else a server does: logins, shops, single fights.
- Not looked at: what a room pays (`Pay.cs` is the place for it), a server that stops in the middle, a second server.
- Two doors were opened by the host of the bots, because the config has no keys for them yet (T-055): from which age on people play together, and what unlocks a raid.

## Seen on the way

Nothing of this was changed: `server/` belongs to others.

1. **Who leaves a fight on purpose cannot enter another room until that fight is over**: "rooms_in_another_room". If nobody else is there any more, it goes on by itself for its whole time. See it: rooms 368 and 369 of
   the thousand. It is meant so (`RaidRooms.Of` says it), but a player may ask why: a fight can last ten minutes.
2. **Two seconds of silence are short on a bad line.** With 4 to 5% loss, two or three losses in a row are enough, and the phone needs a new connection: 122 times in the thousand with its 3,210 phones. The bots' line knows only the slow
   way in which TCP sends again, so it is somewhat worse than life.
3. The server writes 26 errors at its start because the config is not complete (T-055). The judge counts errors only after the start: there were none in any run.

## Does the judge see faults?

Each of these was put into a copy of the server, and the 20 rooms of the check ran against it.

| Fault | What the check said |
|---|---|
| A closed room is never forgotten | leftover BAD: 20 rooms, 40 objects in memory |
| A phone is never forgotten | leftover BAD: 62 phones |
| Every fourth fight gets no end | finish BAD: 11 of 20, and 8 fights open in the database |
| The server saves another hash | truth BAD: 37 things wrong |
| Phones are told another tap than the server plays | **not seen at first**: in the short fight no tap counted. Now half of the bots play by hand and a second wave makes the skills ready: truth BAD, 32 things wrong |

A bad room repeats: before the bots came back from a break in the lobby, room 73 failed in the run of 100, in the one of 150 and alone with `--seed 51 --room 73`, each time at the same place.
