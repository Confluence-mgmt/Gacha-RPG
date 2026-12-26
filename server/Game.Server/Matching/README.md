# Raids with strangers

One tap, and a raid with others starts (13.1). The way of FlexMatch and PlayFab: whoever waits longest is served first, and the rules get wider
with the wait (docs.aws.amazon.com/gamelift/latest/flexmatchguide, "expansions"). MagicOnion and LogicLooper bring no matchmaking, only the connection.

| File | What it does |
|---|---|
| `Matchmaker`, `MatchSearch`, `MatchQueue`, `MatchRules`, `Borrowing` | The rules. No clock, no database, no connection |
| `MatchTerms` | What /config will say. **Until T-055 brings it, the line is closed for everybody** (`matching_closed`), and the log names what is missing |
| `MatchKeeper` | The line of this server: one lock, the phones, the groups under way |
| `MatchDoor` | What the database knows about whoever joins, and once a round about everybody who waits |
| `MatchGroups`, `MatchStore` | Units to borrow: saved, looked up, put into a fight |
| `MatchHub`, `MatchPhone`, `MatchJob` | The connection, and the look every `Matching:RoundMs` |

## From the tap to the fight

1. The app connects to `IMatchHub` and calls `Join` with four units, the most liked first. The first one always comes along, and its power (HP, ATK and DEF with all that
   it wears) is what players are compared by. Checked here: version and config, age, what is unlocked (`IRoomGate`: raids with others and Giant Bosses of `Progress/`), the
   switches, own units, energy for the raid (anybody can become the host), own blocks, not in a room.
   The power is that of this moment. Whoever changes the unit while waiting brings the new one: a stronger friend does nobody any harm in co-op.
2. Every round `MatchKeeper.LookAsync` asks the database about all who wait: age, blocks among them, session, whether the raid is open and on. Whoever may not wait
   any more is told so. Then `Matchmaker.Round`. Whoever joined while it asked sits this one round out. No answer from the database: nothing has happened, and they wait on.
3. After `OfferAfterMs`, and again each time so much later, `OnOffer`. A yes starts in the next round, together with others who fit and have not said no.
4. `OnFound`: the group has a public room (`Rooms/RoomGroups.cs`) with a seat for each. The app connects to `IRoomHub` and joins with an empty code. When all are there the
   countdown runs by itself. Whoever has not come after `GatherMs` loses the seat, and the others go on. The host pays; one who has too little by then is out, and another one is the host.
5. When the fight begins the free seats are filled with borrowed units, and nobody to borrow from is no problem: then the players bring them, the host first.

After that it is a room like any other, also for "Again": the next fight fills its free seats anew. When the first start fails for a reason of the raid (closed, switched off, a unit is gone), the
players stand in an ordinary lobby and see why.

## Rules for whoever changes it

- **One lock.** `MatchKeeper` never waits, asks the database or takes the lock of a room while it holds its own. Time is `RoomClock`: it only goes forward.
- **No ghosts.** A connection that ends is out of the line in the same moment. A second phone of a player takes over the place when it joins, not when it only connects.
- **Nobody learns anything about somebody else.** Every reason that a phone hears is about its own player. Who does not fit for whatever cause just waits on.
- **Never two connections to the database at once.** Whoever holds one and waits for a second can bring the whole server to a stop when many do it together, as after every restart. `JoinsAtOnce`
  joins ask at the same time, the others wait their turn.
- A phone that is not the newest of its player stays only while it waits. `_open` has every connection, and `MostPhones`, the idle cut and the stop go over that.
- Leaving counts, in the line and in the room before the first fight, and so does not coming. Too often costs a pause. In the line a lost connection is free.
- Everything is in memory. A server that stops says `matching_server_stops`, and the next one starts with an empty line. With a second server each has a line of its own: then a region needs one server for it.
- Every number of balance is in `MatchTerms`; `MatchSettings` says only what the server can bear. How long a round takes with many: `MatchSpeedTests`.

## Units to borrow

- When a fight in any room begins, the first unit of each player is copied into `match_lenders`, one row for each player. Without its id in the box and without Luck. Nothing in
  it names the owner; the row does, for the export and the deletion, and it goes with the account.
- **Never of somebody who may not play with strangers**: nothing is saved then, and an older copy is removed. When it is read, the table of ages is asked again for the owner and each of
  the group, and blocks count in both directions.
- Only of the same config, or the numbers in it would be wrong. After every new config there is nothing to lend for the first raids.
- Others see the unit and the tag of the owner (`RoomFightInfo.Borrowed`), and the app has to label it. In the fight it has a seat that nobody has. The server leaves that seat at the first tick, so
  auto plays it by the settings of its owner. It gets no reward, and the owner neither gives nor gets anything.

## Numbers for /config (T-055)

Proposed, where the spec has none. Tests: `MatchKnobsFeature`.

| Name | Proposed | From |
|---|---|---|
| seats | 4 | 13.1, `combat.battle.unitsPerParty` |
| steps (after ms, power, delay ms) | 0: 10%, 50. 5000: 15%, 100. 10000: 25%, 150 | 25% is 13.1, the way there is ours |
| offerAfterMs | 20000 | 13.1 |
| borrowPowerBp | 2500 | "similar power", as for players |
| recentMs | 604800000 (7 days) | ours |
| freeLeaves, freeLosses, leaveWindowMs, pauseMs | 5, 8, 300000, 30000 | ours |
| mostBlocked | 200 | the limit of the block list of T-056 |
| gatherMs | 10000 | ours |
| power of a stat | the same weights as for the Arena | ours |
| regions | one name for each region with a server | the launch has one |
