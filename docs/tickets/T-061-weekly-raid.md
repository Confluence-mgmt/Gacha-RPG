## T-061 Weekly Raid

**User:** My team fights the boss of the week for the best materials

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 13.3, 13.4, 13.6, 5.2 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code
- R43: Energy, logins and missions: days start at 04:00 UTC, the clock of a phone never counts
- R45: Nightly jobs give only through `ChangeHandler.RunForJobAsync`. The error of one player never stops the others

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/WeeklyRaid/` `server/Game.Server.Tests/WeeklyRaid/` `shared/Game.Contracts/WeeklyRaid/` `server/Game.Server/Migrations/0014_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-050, T-056

**Done when:**
1. The boss of the week changes on Monday 04:00 UTC, by a list in the config, without a server start; a fight begun before counts for the old week → `RaidWeekTests.Change`
2. Full rewards from the first 3 wins of a week, then gold and materials only; two rooms that end at the same moment never give a fourth full reward → `RaidRewardTests.ThreeAWeek`
3. 7 crystals a week in total, over all levels; the frame for level 5 once for ever → `RaidRewardTests.SevenCrystals`
4. Each row of the table in 13.4 that touches rewards: left on purpose, no input at all (3 times a day in full, then half), server restart → `RaidRewardTests.DisconnectTable`
5. Three changeable rules for each boss come from the config and reach the sim as data → `RaidWeekTests.Rules`
6. A win counts for the guild goal of the guild the player was in when the fight began, once → `RaidRewardTests.GuildCount`
7. Below player rank 20 or without an awakened unit: refused by the server → `RaidWeekTests.Gate`

**From T-058:** ask `IPlayerUnlocks` for `Feature.WeeklyRaid`, first in the change.

**From T-056 (guilds):** a won raid counts for the guild through `PlayerGuild.BeginAsync(change, fight, others)`, once at the start, with a new id made by the server, and `WonAsync(change, fight)` in the change of each player who did enough. False means that it counts for no guild or was told before. Each new call needs `[Asks]` or `[AsksNobody]`, each table an entry in `AddPlayerTables` (`server/Game.Server/Privacy/README.md`).

**Must-hold:** 3, 5

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0014. Rooms come from T-050 and guild goals from T-056: use them, change nothing there.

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

##### 13.3 Weekly Raid

- One boss from Monday 04:00 UTC to the next Monday. Five levels. Unlimited tries.
- Full rewards from the first 3 wins a week per player. After that, gold and materials only.
- Rewards: Ascension cores, unit Limit Break Stones, 7 crystals a week in total, a cosmetic frame for level 5.
- Bosses rotate. Launch has 2 raid bosses with 3 changeable rules each.

##### 13.4 Disconnects

| Case | Result |
|---|---|
| Lost connection | Auto rules take over after 3 s. The player can return for the whole battle and still gets rewards |
| Player leaves on purpose | Auto takes over. No reward for that player |
| Host leaves | Nothing breaks. "Host" only means who paid and whose Luck counts most. Both are locked at the start |
| No input at all from a player | Full rewards 3 times a day, then half |
| Server restarts | Room closes, energy refunded, apology text |

##### 13.6 Guilds

30 members, a leader and 3 officers, invite or open. One screen: members, this week's raid progress, open guild rooms. **Weekly guild goal:** total raid wins with three reward steps for every member who took part. Guild shop. Names are filtered and can be reported. Text chat comes later, because it brings moderation duties.

**Done when:** 4 real phones on 4 networks finish a raid; one phone in airplane mode for 20 seconds returns to the fight; 95% of 1,000 bot rooms finish; a room fills or offers borrowed units within 20 seconds.

##### 5.2 What unlocks, and when

| Unlock | Condition |
|---|---|
| Daily missions, shop | Stage 1-3 |
| Equipment upgrade | Stage 1-5 |
| Friends and co-op | Stage 1-10 |
| Giant Bosses (Advanced) | Chapter 1 clear |
| Arena | Player rank 10 |
| Awakening | Chapter 2 clear |
| Guilds | Player rank 15 |
| Weekly Raid | Player rank 20 and one Awoken unit |
| Ascension | First Ascended unit at its level cap |

#### 23. Edge cases that apply

**Co-op.** Two players take the last seat: one gets it, one sees the list again. Same account on two phones: the newest wins and the old one closes. Different app versions: cannot join, with a clear update message. A player's unit is changed elsewhere during the fight: the fight uses the saved copy.

**Time.** All days start at 04:00 UTC on the server. Daylight saving changes nothing. Event ends during a battle: rewards still count if it started in time.
