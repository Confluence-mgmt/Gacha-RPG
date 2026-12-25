## T-048 Energy, login rewards and missions

**User:** There is something to do and to get every day

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 11.2, 11.3 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Daily/` `server/Game.Server.Tests/Daily/` `shared/Game.Contracts/Daily/` `server/Game.Server/Migrations/0007_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. One point every 3 minutes, worked out from the clock of the server, never above the cap unless a refill put it there → `EnergyTests.Refills`
2. Rank up refills. Three refills a day at most, 3 crystals each → `EnergyTests.RefillLimit`
3. Story is free for the first 7 days of an account → `EnergyTests.FirstWeekFree`
4. A day starts at 04:00 UTC, also when clocks change → `DayTests.StartsAtFour`
5. Login, daily and weekly missions are claimed once, also from two phones → `MissionTests.ClaimOnce`
6. A free daily player gets what 11.3 says from these sources in 30 days → `MissionTests.MonthlyCrystals`

**Already on main (PR 30):** the pure rules in `server/Game.Server/Daily/` with their tests. What is left: contract, service, storage, the one-time lists of 5.3 and the attack review. Read rank and energy under the lock of the player, save `EnergyBook.Settle` at each login too, give back what a lost room really cost and only once.

**Must-hold:** 4, 5

**Notes:** Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0007. Time comes in through .NET's `TimeProvider`, so tests can move it. Missions count events that other features report through one small interface.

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

##### 11.2 Energy

- 1 point every **3 minutes** [GS]. Cap 60 at rank 1, plus 1 per rank, up to 160. Rank up refills it.
- Story stages cost 5 to 12. Farming 10. Giant Boss 15 to 25.
- **The story is free for an account's first 7 days** [GS]. Joining co-op is always free [GS]. A failed co-op battle refunds the host.
- One refill of 60 costs 3 crystals, up to 3 a day.

##### 11.3 Free crystals

GS players estimate about 250 a month [GS]. Our steady monthly target is 220:

| Source | Per month |
|---|---|
| Daily missions, 1 a day | 30 |
| Login, 8 a week | 34 |
| Weekly missions, 5 a week | 21 |
| Two events, 30 each | 60 |
| Arena | 20 |
| Weekly Raid, 7 a week | 30 |
| New story, first clears, mail | 25 |
| **Total** | **220** |

That is 48 pulls a month, so a free player gets a featured unit about every 5 weeks on average. New accounts also earn about 600 crystals in their first 30 days.

#### 23. Edge cases that apply

**Time.** All days start at 04:00 UTC on the server. Daylight saving changes nothing. Event ends during a battle: rewards still count if it started in time.
