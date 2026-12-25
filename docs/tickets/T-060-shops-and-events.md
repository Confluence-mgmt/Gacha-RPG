## T-060 Shops and events

**User:** I spend what I earned, and every two weeks something new is on

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 11.1, 11.2, 12.2, 5.3 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code
- R43: Energy, logins and missions: days start at 04:00 UTC, the clock of a phone never counts
- R45: Nightly jobs give only through `ChangeHandler.RunForJobAsync`. The error of one player never stops the others

**Borrows:** What is there: the change handler, wallet and box, the config types, the rules in `Drops`, `Growth` and `Equipment` for shape and names. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Shops/` `server/Game.Server.Tests/Shops/` `shared/Game.Contracts/Shops/` `server/Game.Server/Migrations/0013_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features, `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043, T-048

**Done when:**
1. One shop class for all: medals, dupe tokens, guild marks, event currency, box space with crystals. A new shop is only config → `ShopRulesTests.OneShopForAll`
2. Stock for each player, each day, week, month, event or once for ever; bought from two phones at once never goes below zero → `ShopTests.StockHolds`
3. The price on the screen is the price paid: when the config changed in between, it is refused and the shop reloads → `ShopTests.PriceChanged`
4. Unit event and collection event are templates: publishing one needs only config → `EventRulesTests.OnlyConfig`
5. An event starts and ends at an exact moment; a battle begun in time still counts; the shop stays open 7 days longer; left-over currency then turns into gold, nothing vanishes without a word → `EventRulesTests.Edges`
6. The last item of a collection shop is gold without end, and can never be worth more than the stages that earn it → `ShopRulesTests.EndlessGold`
7. Two events at once with the same or different currency do not mix → `EventRulesTests.TwoAtOnce`

**Already on main (PR 32):** the pure rules in `server/Game.Server/Shops/` with their tests. What is left: contract, service, storage, the job for left-over currency and the attack review.

**Allowed:** in `server/Game.Server.Tests/Growth/GrowthContent.cs` the source of the unit "ub" becomes a stage drop.

**From T-047:** as soon as an event stage has drops, this feature registers `IStageRelease` with the times of its events, or the server does not start.

**From T-056:** the guild shop is an ordinary shop priced in `guild_mark`. Should only members buy there, ask `GuildOfAsync`.

**Must-hold:** 1, 5

**Notes:** First part: the pure rules with their tests, no database, no service, no shared file; they may start before the tickets this one is blocked by. Second part: contract, service, storage and an attack review. Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0013. Nothing here is bought with real money: purchases are a ticket of their own and need the store accounts. No false hurry: a shown end time is the real one.

**Missing in the config, from part 1:** shops: several prices and goods for each line, stock with its period, opening times, most for each purchase, most held of an item. Events: template, start, end, shop, currency, gold for what is left over, currency for each stage or energy, the co-op boss, the unit, days the shop stays open, levels, bosses and copies of a unit event, each stage's worth in gold. An event that has begun stays in the config for good; line ids and event currencies are never used again.

**For part 2:** read holdings and purchases under the lock of the player, call `CheckFollows` when a new config loads, tell the player about every `Leftover`, store the answer of `Enter` when a fight begins and pay exactly that.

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

##### 11.2 Energy

- 1 point every **3 minutes** [GS]. Cap 60 at rank 1, plus 1 per rank, up to 160. Rank up refills it.
- Story stages cost 5 to 12. Farming 10. Giant Boss 15 to 25.
- **The story is free for an account's first 7 days** [GS]. Joining co-op is always free [GS]. A failed co-op battle refunds the host.
- One refill of 60 costs 3 crystals, up to 3 a day.

##### 12.2 Event templates

1. **Unit event.** Farm one free unit to full Limit Break over 14 days. Four levels plus a co-op boss.
2. **Collection event.** Farm currency from any mode and spend it in a shop. The last item is unlimited gold so nothing is wasted.

An event is only config and art. Publishing one needs no app update.

##### 5.3 Why they come back

| When | Reason |
|---|---|
| Day 2 | 5★ choice ticket for finishing the day 1 mission list. Said out loud at the end of day 1 |
| Days 1 to 7 | Story costs no energy [GS]. A 7-day login track ends in 30 crystals |
| Week 1 | First Awakening, aimed at day 5 or 6 for a daily player |
| Week 2 | Weekly Raid opens. The guild has a shared weekly goal |
| Every 2 weeks | New limited unit and event |
| Every month | Arena season, new raid boss rotation |

#### 23. Edge cases that apply

**Time.** All days start at 04:00 UTC on the server. Daylight saving changes nothing. Event ends during a battle: rewards still count if it started in time.

**Money.** Purchase finishes while the app is closed: granted at next start. Store is down: clear message, no crystals promised. Player deletes the account with crystals left: warn, then delete.
