## T-056 Friends and guilds

**User:** I add friends, join a guild and reach a weekly goal together

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 13.5, 13.6, 5.2 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code
- R45: Nightly jobs give only through `ChangeHandler.RunForJobAsync`. The error of one player never stops the others

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Social/` `server/Game.Server.Tests/Social/` `shared/Game.Contracts/Social/` `server/Game.Server/Migrations/0010_*.sql` `server/Game.Server/Migrations/0018_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. Friends: 100 at most on both sides, by code or from the results screen; asking twice, asking each other at once and a blocked player are all answered right → `FriendRulesTests`
2. A first battle with each new person gives 1 crystal, 100 in total, never twice for one pair, also after unfriending or a new code → `FriendRulesTests.FirstBattleOnce`
3. Guild roles: who may invite, accept, remove, promote, change the text and hand over is one table, and each cell is tested → `GuildRulesTests.EveryCell`
4. A leader who is gone for 30 days is replaced by the most active officer; without an officer by the most active member; the last member leaving closes the guild → `GuildRulesTests.LeaderGone`
5. 30 members at most: two players taking the last place at once, one gets it → `GuildTests.LastPlace`
6. Weekly goal: three steps, each paid once to every member who took part that week; leaving, joining another guild and coming back pays nothing twice → `GuildRulesTests.GoalOnce`, `GuildTests.GoalOnce`
7. Names go through a filter (wide letters, look-alikes, spaces between letters), can be reported and reset by the admin → `NameTests.Filter`
8. Nobody under 13 has friends or a guild (18.4), and an unlock below the rank of 5.2 is refused → `SocialTests.Gates`

**Already on main (PR 33):** the pure rules in `server/Game.Server/Social/` with their tests. What is left: contract, service, storage, friend codes, reports, the admin reset of a name, and the attack review. The config also needs `LeastDaysToLead` and `AllowedWords`.

**Guilds, the last part:** migration 0018. Service and storage, `GuildTests.LastPlace`, `GuildTests.GoalOnce`, goal mails, the nightly change of leader, reports, the admin reset of a name, the gate.

**Already on main (PR 48):** friends, blocks, requests by code and after a battle. Left: guilds (PR 52, in review).

**Must-hold:** 4, 5

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0010. The word list of the filter is our own small file with placeholder words of this project, not a downloaded one; the rules around it matter here. A name never goes into the log. Codes are random, cannot be counted through, and tries are limited. Online status shows only to friends.

**From part 1, for part 2:** store the ids of the players a friend reward was paid for, and their sum, and keep both after unfriending. Keep `PlayerWeek` and `LeftAt` with the player, also after leaving a guild. One win for each battle and player. Lock the guild before each call, and two friends in a fixed order. Goal rewards for other members go out by mail. Send the app only `Seen`, never `Hidden` or the raw states. The `Key` of a guild is unique. Never log a `NameAnswer`. The config needs every value of `SocialRules.cs`; limits that the spec does not give, first values: a request lives 14 days, wait 24 h after leaving, 5 removals a day, goal steps 20, 50 and 100. The server needs ICU, or the name filter refuses to start.

**From the review, for part 2:** lock the player as well as the guild. The friend code of a child answers exactly like a code that does not exist, also for somebody whose rank shows that the feature must be open.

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

##### 13.5 Friends

100 friends. Add by code, or from the results screen. See online status and join an open room with one tap. A first battle with each new person gives 1 crystal, up to 100 in total [GS idea].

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

**Social.** Blocked player joins by code: refused. Guild leader gone for 30 days: the most active officer becomes leader. Rude name: filtered, reportable, resettable by admin.
