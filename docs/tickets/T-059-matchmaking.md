## T-059 Public raid matchmaking

**User:** I tap once and a raid with others starts

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 13.1, 19.2 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Matching/` `server/Game.Server.Tests/Matching/` `shared/Game.Contracts/Matching/`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-050, T-056, T-062

**Done when:**
1. Same boss and level, closest region, power within 25% both ways; the range never grows beyond what the config allows → `MatchRulesTests.WhoFits`
2. Who waits longest is served first, and nobody is passed over for ever: 100,000 random queues → `MatchRulesTests.NobodyForgotten`
3. After 20 seconds the offer to fill the seats with borrowed units, labeled, run by auto rules. A raid never fails to start for lack of people → `MatchRulesTests.TwentySeconds`
4. A player leaves the queue, loses the connection, or joins twice from two phones: no ghost keeps a seat → `MatchTests.NoGhosts`
5. Blocked players are never put together, players under 13 never enter → `MatchRulesTests.NeverTogether`
6. Units to borrow come from recent players of similar power, as a saved copy, without anything that names a private person beyond the shown name → `BorrowTests.Copy`
7. Another version of the app never matches → `MatchRulesTests.SameVersion`

**Already on main (PR 37):** the rules in `server/Game.Server/Matching/` with their tests. What is left: the queue on the server under one lock, the messages to the phones, saving units to borrow, the move into a room. Times are `GetElapsedTime` since the start of the server, read inside the lock; call `Remove` when an age changes or somebody is banned; `MostBlocked` is the same number as the limit of the block list of T-056 (200).

**Must-hold:** 3

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. One server at launch, so the queue lives in memory and starts empty after a restart; players are told and queue again. Look first whether MagicOnion or LogicLooper bring something for it. No bought matchmaking service.

**From part 1, for part 2 and the config:** only who can pay joins, since anyone may become host. Refuse somebody who is in a room already. Save lent units without personal data, never those of children. Call `Leave` when an age band changes while waiting, and `Borrowing.Fill` when the fight begins. Missing in the config: `Seats`, `Steps`, `OfferAfterMs`, `FreeLeaves`, `LeaveWindowMs`, `PauseMs`, `RecentMs`, `BorrowPowerBp`, the regions and the level of a raid. A "yes" to borrowed units also takes along who has not answered: real players are better than lent units.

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

##### 19.2 Bots

- **Balance bot:** plays every stage with three team types and reports time and win rate.
- **Player bot:** goes through the first 7 days using only server calls.
- **Room bots:** 1,000 co-op rooms with random delay, loss and quitting.
- **Banner bot:** 1,000,000 pulls.

#### 23. Edge cases that apply

**Co-op.** Two players take the last seat: one gets it, one sees the list again. Same account on two phones: the newest wins and the old one closes. Different app versions: cannot join, with a clear update message. A player's unit is changed elsewhere during the fight: the fight uses the saved copy.
