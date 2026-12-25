## T-058 Stages, unlocks and the first session

**User:** I start playing in one tap and know what comes next

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 5.1, 5.2, 5.3, 12 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code
- R27: A 10+1 pull gives and shows eleven results
- R43: Energy, logins and missions: days start at 04:00 UTC, the clock of a phone never counts
- R44: Odds are proved three ways: exact calculation, page equals roll, random run within 6 standard deviations. A free choice is once per account

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Progress/` `server/Game.Server.Tests/Progress/` `shared/Game.Contracts/Progress/` `server/Game.Server/Migrations/0012_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-046, T-052

**Done when:**
1. First session: each step of 5.1 can be done once, in order, and goes on after the app was killed at any step → `FirstSessionTests.EveryStepResumes`
2. The starter is one of three, chosen once, kept forever → `FirstSessionTests.OneStarter`
3. The free 10+1: one 5-star or better guaranteed, redrawn up to 10 times, then exactly one result is kept. Only the kept result enters the box, the units of the others never; the odds are the shown ones; it moves no counter of a paid banner → `FirstSummonTests`
4. Two phones that keep at once keep one result; a redraw after keeping is refused → `FirstSummonTests.KeepOnce`
5. A stage opens when the one before is won; Hard after Normal. Each of the 3 goals gives 1 crystal once for ever → `StageRulesTests.GoalsOnce`
6. Every unlock of 5.2 is one table in the config-like rules, tested just below and at the condition; the server refuses a locked feature, not just the screen → `UnlockRulesTests.EveryRow`
7. One clear next goal is worked out for Home for every state, also when everything is done → `NextGoalTests.NeverEmpty`
8. Daily stages: the element changes by weekday, all on weekends; an event day starts at 04:00 UTC → `StageRulesTests.Weekday`

**Already on main (PR 36):** the pure rules in `server/Game.Server/Progress/` with their tests; a service asks only `ProgressBook`, and `Use` before anything for a feature. What is left: contract, service, storage and both reviews.

**From T-045:** recipes that wait for a won chapter stay closed until this feature registers `IChaptersWon`; the unlock `EquipmentUpgrade` is not checked by equipment yet.

**From T-056:** friends stay closed until this feature registers `IStageWinners` (and T-062 `IPlayersWho`).

**From T-019:** the damage table of spec 6.10 fits parties with True Arts. Awoken and Ascended parties do far more (19,200 at level 80, 31,500 at 90, against 11,200 and 13,700). Before Pro and Awoken stages are made, the balance tool gets a row for each tier, measured, and their enemies are tuned with it.

**Is a stage out? (T-047):** one seam answers it for the page of odds and for entering a stage; events answer with the times of T-060. A stage that can be played always shows its odds before the first fight.

**Each new stage is measured (T-052):** effects that stack on a basic attack that hits everybody made one replay take 35 s; the server gives up after 5 s and nobody could win. The balance tool (`limits.workPerTick`) must run over every new stage.

**Must-hold:** 1, 5

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0012. Winning a stage is said by T-052 (the checked battle), never by the phone. The roll itself is the class of T-046. Text of the story scenes is not here.

**From part 1, for part 2:** save the whole `ProgressState` after every change, and call `Settle` at login, at a new player rank and after a unit grew, or something that was open can close again. A battle is finished with the book of the config it began with. The service asks `UnlockBook.Check` before anything of a feature. Ten redraws are eleven draws. Stage 1-1 must give an XP item and a piece of equipment, or step 8 of the first session cannot be done: T-055 checks that when loading. Missing in the config: chapter, `hardOf`, `after` and goals of a stage, the unlock table, the starters, the stages of the first session, the free banner (without `hardAt`) and its redraws, the daily stages with their elements.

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

##### 5.1 First session, target 12 minutes

| Step | What the player sees | Rule |
|---|---|---|
| 1 | Logo, then one tap to start. No account form | Guest account made silently |
| 2 | Age question, neutral wording | Section 18.4 |
| 3 | A fight at full power: 4 maxed units against a giant boss | Teaches skill, then Arts, then Break. 90 seconds. Cannot be lost |
| 4 | Story scene, 5 lines, skippable | |
| 5 | Choose 1 of 3 starters (Fire, Water, Earth) | Kept forever. All three remain obtainable |
| 6 | Free 10+1 summon | One 5★ or better guaranteed. Can be redrawn up to 10 times, then one result is kept |
| 7 | Auto-built team, story stage 1-1 | |
| 8 | Level up one unit, equip one item | |
| 9 | Stages 1-2 and 1-3 | |
| 10 | Home screen with one glowing button: Continue | |

Nothing is sold in the first session. Notification permission is asked only after the first time energy would run out.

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

##### 5.3 Why they come back

| When | Reason |
|---|---|
| Day 2 | 5★ choice ticket for finishing the day 1 mission list. Said out loud at the end of day 1 |
| Days 1 to 7 | Story costs no energy [GS]. A 7-day login track ends in 30 crystals |
| Week 1 | First Awakening, aimed at day 5 or 6 for a daily player |
| Week 2 | Weekly Raid opens. The guild has a shared weekly goal |
| Every 2 weeks | New limited unit and event |
| Every month | Arena season, new raid boss rotation |

#### 12. Game modes

| Mode | At launch | Details |
|---|---|---|
| Story | 3 chapters, 10 stages each, Normal and Hard | 60 stages. 3 bonus goals each, worth 1 crystal per goal |
| Daily stages | XP, gold, evolution, equipment materials | Element changes by weekday, all on weekends [GS] |
| Giant Bosses | 3 bosses, Advanced, Pro, Awoken | Solo or co-op. Drop fragments and strong equipment [GS] |
| Weekly Raid | 1 boss a week, 5 levels | Co-op endgame, section 13 |
| Arena | Attack other players' teams | 12.1 |
| Events | 2 templates | 12.2 |

##### 12.1 Arena

- You fight another player's team, run by the auto rules. No live connection needed.
- **5 tries stored, one back every 30 minutes** [GS]. No energy.
- Beginner: 10 wins to leave, losses cost nothing [GS]. Fighter: ranks H to SS, win a badge, lose a badge [GS]. Master: rating and a monthly table.
- Damage and healing are reduced so fights last 40 to 90 seconds: damage 60%, healing 80%.
- No duplicate units in a team [GS].
- Defense teams are saved copies. Editing a team never changes a fight in progress.
- The season resets monthly. Medals buy Limit Break Stones at 700 [GS], energy items and Awoken Souls.
- With few players online, fill the list with house teams built by us and marked as such.

##### 12.2 Event templates

1. **Unit event.** Farm one free unit to full Limit Break over 14 days. Four levels plus a co-op boss.
2. **Collection event.** Farm currency from any mode and spend it in a shop. The last item is unlimited gold so nothing is wasted.

An event is only config and art. Publishing one needs no app update.

##### 12.3 After launch, in this order

1. Battle Pass and ranking events. 2. Story chapter 4. 3. Dream Awakening and its element road mode. 4. Crests. 5. True Weapons. 6. Food. 7. Tower. 8. Idle expeditions. 9. Large raids with two teams per player.

**Content promise after launch:** one new unit and one event every 14 days. GS ships new content about every 11 days. The art pipeline must produce a finished unit in less time than that before launch is approved (Phase 8).

#### 23. Edge cases that apply

**Summon.** Connection drops after paying: the retry returns the same units. Banner ends between tap and arrival: refused, nothing charged. Crystals run out on another phone: refused, balance refreshed. Box full: mailbox. Rates changed while the screen was open: refused, screen reloads.

**Battle.** App killed mid-battle: offer to resume from the saved inputs within 10 minutes, or give up and refund the energy. Phone call: pause. Everyone dies on the same tick as the boss: the player wins. Two breaks in one tick: count one. Revive at the moment of wave change: allowed. Healing above maximum: ignored. Battle longer than 10 minutes: ends as a loss.
