## T-057 Arena on the server

**User:** I fight other players' teams and climb

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 12.1, 11.1, 5.2 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code
- R45: Nightly jobs give only through `ChangeHandler.RunForJobAsync`. The error of one player never stops the others

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Arena/` `server/Game.Server.Tests/Arena/` `shared/Game.Contracts/Arena/` `server/Game.Server/Migrations/0011_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-052

**Done when:**
1. 5 tries stored, one back every 30 minutes from a time stamp, the part of a try already waited for is never lost → `ArenaRulesTests.Tries`
2. Beginner: 10 wins to leave, losses cost nothing. Fighter: ranks H to SS, win a badge, lose a badge, both ends hold. Master: rating → `ArenaRulesTests.EveryRank`
3. The rating comes from the usual method (name the source), whole numbers only; two friends who beat each other in turn gain nothing in sum → `ArenaRulesTests.NoRatingFromNothing`
4. The list shows fair opponents and never the player; with few players it is filled with house teams, marked as such → `ArenaRulesTests.OpponentList`
5. No unit twice in a team. A defense team is a saved copy: editing never changes a fight in progress → `ArenaTests.SavedCopy`
6. The server replays each fight with the two teams it saved; an edited result, another opponent or a second report for one fight gives nothing → `ArenaTests.EditedResult`
7. A fight begun and never finished counts as a loss after a while, so that nobody quits a losing fight for free → `ArenaTests.QuitIsALoss`
8. The monthly reset pays medals and crystals once, on any number of servers, also when it runs days late → `ArenaTests.SeasonOnce`. The medal shop sells only through T-060

**Already on main (PR 35):** the pure rules in `server/Game.Server/Arena/` with their tests. What is left: contract, service, storage, the job at the end of a season and the attack review.

**Must-hold:** 3, 4, 5

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0011. Damage 60% and healing 80% are values of the fight, given to the sim, not a change of it; if the sim has no place for them, say so in the report. Text and ids as in the config.

**From part 1, for part 2:** lock both players, in a fixed order, when a fight ends (the change handler cannot do two yet: agree on the change to it first). At the end of a season first end the overdue fights, then freeze the table, then move the players over. Pass the power of the best team a player has, not of the saved one. `RunForJobAsync` refuses a day more than 5 days back: and the day is part of what makes a job unique, so a job that runs again on another day is a new one. A season can end late, so do not trust that alone: the row of player and season gets a mark "paid", set in the same change as the reward, under the lock of the player, and a season with the mark is never paid again. Test it with two runs on two different days, ten days late. The config needs every value of `ArenaRules.cs`, and strong house teams, or a strong player has easy prey for ever.

**From the review, for part 2 and the config:** `FightMs` is longer than the 10 minutes of a battle plus the time to send it, or an honest late win is lost. Overdue fights are settled when the app opens, not only at night. A fight is against the copy of the team that was shown in the list, also when its owner has saved another one since.

**For part 2:** keep the copy of a defense team as long as an offer or an open fight names it. Call `ComeBack` when the app opens. For the config: an empty `WeakWinReward`, and house teams up to the strongest players, or the strongest player of a small Arena lives off prey.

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

##### 12.1 Arena

- You fight another player's team, run by the auto rules. No live connection needed.
- **5 tries stored, one back every 30 minutes** [GS]. No energy.
- Beginner: 10 wins to leave, losses cost nothing [GS]. Fighter: ranks H to SS, win a badge, lose a badge [GS]. Master: rating and a monthly table.
- Damage and healing are reduced so fights last 40 to 90 seconds: damage 60%, healing 80%.
- No duplicate units in a team [GS].
- Defense teams are saved copies. Editing a team never changes a fight in progress.
- The season resets monthly. Medals buy Limit Break Stones at 700 [GS], energy items and Awoken Souls.
- With few players online, fill the list with house teams built by us and marked as such.

##### 11.1 Currencies at launch

| Currency | From | Spent on |
|---|---|---|
| Crystals, paid and free counted apart | Purchases, play | Pulls, continues, energy, box space |
| Gold | Everything | Growth |
| Energy | Time, items | Stages |
| Awoken Souls | Bosses, missions | Awaken, Ascend |
| Fragments and raid cores | Giant Bosses, Weekly Raid | Awaken, Ascend |
| Evolution and enhance materials | Daily stages | Evolve, equipment |
| Limit Break Stones, unit and equipment | Arena, events, tokens | Limit Break |
| Arena Medals | Arena | Arena shop |
| Dupe Tokens | Extra copies | Token shop |
| Guild Marks | Guild goals | Guild shop |
| Event currency | Events | Event shop, open 7 days after the event |

Every other GS currency waits until the feature that uses it ships.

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

**Battle.** App killed mid-battle: offer to resume from the saved inputs within 10 minutes, or give up and refund the energy. Phone call: pause. Everyone dies on the same tick as the boss: the player wins. Two breaks in one tick: count one. Revive at the moment of wave change: allowed. Healing above maximum: ignored. Battle longer than 10 minutes: ends as a loss.

**Time.** All days start at 04:00 UTC on the server. Daylight saving changes nothing. Event ends during a battle: rewards still count if it started in time.
