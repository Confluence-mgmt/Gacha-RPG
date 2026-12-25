## T-050 Raid room on the server

**User:** Four players fight one boss together

**Lane:** serial

**Read:** This file is enough, with `server/README.md`. The spec sections 13.1, 13.2, 13.4 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code
- R23: The view is mirrored in the client only. `Game.Sim` keeps its coordinates

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Rooms/` `server/Game.Server.Tests/Rooms/` `shared/Game.Contracts/Rooms/` `server/Game.Server/Migrations/0008_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-047, T-048, T-052, T-065

**Done when:**
1. Create, join by code, choose a unit, ready, countdown, fight, results, again → `RoomTests.WholeEvening`
2. 1, 2, 3 or 4 players always bring four units as in 13.1 → `RoomTests.AlwaysFour`
3. The server runs `Game.Sim`; every phone that replays its inputs gets the same hash → `RoomTests.SameHash`
4. Connection lost: auto rules after 3 s, return at any moment with the right state → `RoomTests.ComeBack`
5. Each row of the table in 13.4 → `RoomTests.DisconnectTable`
6. Two players take the last seat: one gets it → `RoomTests.LastSeat`. The same account twice: the newest wins → `RoomTests.NewestPhone`
7. Arts Chain: 3 seconds, 10% a link, 30% at most, only between different players → `RoomTests.ArtsChain`
8. Inputs that are late, invented or for the unit of somebody else are refused and change nothing → `RoomTests.HostileInputs`
9. Another version of the app cannot join and is told why → `RoomTests.VersionCheck`

**Allowed:** part 1 adds one project reference to `Game.Server.csproj`, recorded after the review.

**Already on main (PR 44):** the rules in `server/Game.Server/Rooms/` with their tests. What is left: hub, loop, migration 0008, energy, rewards, all `RoomTests`. The loop only plays the ticks of `room.Fight`; everything players do goes through the room. Read `IsWon`, `HasLeft`, `Acted` and `Order` before calling `Ended`, which forgets them. `Seat.Left` says nothing about rewards. A fight ends within 7 days, or its energy payment is gone (T-048).

**From T-056:** call `PlayerFriends` for the first battle with somebody, for rooms of friends and for blocks (`server/Game.Server/Social/README.md`).

**Half rewards:** ruling R50; the drops come from `StageLooter` (T-047, `server/Game.Server/Drops/README.md`).

**From T-056 (guilds):** rooms of a guild: register `IGuildRooms.OpenAsync(guild)` with `AddScoped`, only rooms that can still be joined. `PlayerGuild.GuildOfAsync` gives the guild for a room. Lock `friend_books` before a guild.

**Must-hold:** 3, 4

**Notes:** Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0008. MagicOnion StreamingHub and LogicLooper (R3 versions). One loop for each room, no database work inside a tick. Rewards are given in one change after the fight through the class of T-043. Public matchmaking is a later ticket. A missing seam in the sim: ask, do not change `sim/`.

**Tags in the spec:** [GS] build as written. [OURS] build it, the number may be tuned in config. [CHECK] build it behind a config value.

---

# Copied from docs/GACHA_RPG_SPEC.md, version 3.0

#### 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

##### 13.1 Rooms

- Always 4 units in the battle [GS]: 4 players bring 1 each. 3 players: the host brings 2. 2 players: 2 each. Alone: 4.
- The host picks the boss and pays the energy. Guests pay nothing [GS]. Failure costs nothing [GS].
- Room types: Friends, Guild, Public, and a 6-character code.
- Flow: create, choose a unit, ready, 3-second countdown, fight, results, "Again" keeps the room together.
- **Matchmaking for Public:** same boss and level, closest region, power within 25%. After 20 seconds, offer to fill empty seats with units borrowed from recent players, run by auto rules and labeled. A raid never fails to start for lack of people.
- Guests can be removed before the start, never after.
- Communication: 12 stickers and 6 quick phrases. No free chat at launch.

##### 13.2 What makes co-op fun

- Each boss has at least two jobs that must happen at the same time, such as one player breaking while another protects.
- **Arts Chain:** Arts from different players within 3 seconds add 10% damage per link, up to 30% [OURS]. The screen counts it loudly.
- Everyone sees who is ready to cast.
- The result screen praises one thing each player did best.

##### 13.4 Disconnects

| Case | Result |
|---|---|
| Lost connection | Auto rules take over after 3 s. The player can return for the whole battle and still gets rewards |
| Player leaves on purpose | Auto takes over. No reward for that player |
| Host leaves | Nothing breaks. "Host" only means who paid and whose Luck counts most. Both are locked at the start |
| No input at all from a player | Full rewards 3 times a day, then half |
| Server restarts | Room closes, energy refunded, apology text |

#### 23. Edge cases that apply

**Co-op.** Two players take the last seat: one gets it, one sees the list again. Same account on two phones: the newest wins and the old one closes. Different app versions: cannot join, with a clear update message. A player's unit is changed elsewhere during the fight: the fight uses the saved copy.
