## T-046 Summon: banners, guarantee, choice

**User:** I pull, and the guarantee is honest

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 9.1, 9.2, 9.3, 9.4, 11.4 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R15: The tier between 5 stars and Ascended is `awakened` in code and config, never `awoken`
- R27: A 10+1 pull gives and shows eleven results

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Summon/` `server/Game.Server.Tests/Summon/` `shared/Game.Contracts/Summon/` `server/Game.Server/Migrations/0006_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. 1,000,000 pulls through the real server rules land within 0.05 points of every shown rate → `SummonRulesTests.MillionPulls`
2. Nobody needs more than 140 pulls for the featured unit, 80 for the featured item; the averages match 9.1 and 9.3 → `SummonRulesTests.WorstCase`
3. The chance on pulls 59, 60, 69 and 70 is exactly the one shown → `SummonRulesTests.RisingOdds`
4. Counter and guarantee carry over to the next limited banner and survive a new phone → `SummonTests.CarryOver`
5. A lost connection after paying: the repeat gives the same eleven → `SummonTests.RetrySameUnits`
6. A banner that ended, changed rates or too few crystals: refused, nothing charged → `SummonTests.RefusedChargesNothing`
7. Shown odds and rolled odds come from one place → `SummonRulesTests.ShownIsRolled`
8. Every pull is in `pulls` with banner, version, counter and result, and cannot be changed → `SummonTests.PullsAreAppendOnly`
9. The choice after 60 standard pulls works once for each account → `SummonTests.ChoiceOnce`
10. The free choice of a unit is given once per account, also over two banners in different carry groups and from two phones: one record with a unique key (R44) → `SummonServiceTests.ChoiceOncePerAccount`

**Already on main (PR 25):** the pure rules in `server/Game.Server/Summon/` with their tests. What is left: contract, service, storage and the attack review. The page shows a promise holder `ShowNext`, not `Rows`. `Pulls`, which decides when the choice is due, is counted per carry group: the choice itself is once per account.

**Must-hold:** 4, 5

**Notes:** Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0006. Chances are whole numbers in the smallest unit of the config, never floating point. The random numbers come from the cryptographic generator of .NET, without modulo bias, and a test can put its own source in. Direct buying with money is Phase 7.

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

##### 9.1 Limited banner

| Result | Chance per pull |
|---|---|
| Ascended unit | **1.6%** on pulls 1 to 59 |
| 5★ Awoken-type unit | 5.4% |
| 4★ unit | 93.0% |

- **Rising odds:** from pull 60 since the last Ascended, the Ascended chance goes up 6 points each pull: 7.6%, 13.6%, 19.6%, and so on up to 61.6% on pull 69. **Pull 70 is guaranteed.** The extra chance is taken from 4★ first, then 5★.
- **Half the time it is the featured unit.** If not, the next Ascended is guaranteed to be featured.
- **The counter and the guarantee carry over** to every later limited banner. They never reset or expire.
- 50 crystals buys 10+1 pulls. The last pull is 5★ or better. 5 crystals buys one pull. All 11 count toward the guarantee.

**What this gives players.** Checked with exact math and 200,000 simulated players.

| Pulls to get the featured unit | |
|---|---|
| Average | **60** |
| Half of players by | 62 |
| 9 in 10 players by | 113 |
| Worst case possible | **140** |
| Overall Ascended rate including the guarantee | 2.49% |

For comparison, our estimate for GS's paid pulls is about 114 on average, with a ceiling near 28 or 29 multi-pulls. That is an estimate from its published rates. The 5★ rate of 7% in total matches GS.

**The old 200-pull spark is deleted.** With a worst case of 140 it could never trigger.

##### 9.2 Standard banner

Awoken-type 5★ units 7%, 4★ 93%. The last pull of every 10+1 is 5★. After 60 pulls the player picks any one unit from the pool, once per account.

##### 9.3 Equipment banner

Limited 5★ 3.0%, 4★ 20%, 3★ 77%. From pull 33 the 5★ chance rises 8 points per pull, and pull 40 is guaranteed. Half featured, then guaranteed, with carry-over. Average 33, worst case 80. Costs the same as units.

##### 9.4 Rules

- The banner screen shows the full odds table, the current chance, the counter, and whether the next one is guaranteed.
- Paid and free crystals have identical odds.
- Off-banner Ascended results come from a fixed list shown on the banner.
- If the box is full, units go to the mailbox.
- The reveal can be skipped. Its colors never lie about the result.

**Done when:** a test rolls 1,000,000 pulls through the real server code and lands within 0.05 points of every shown rate; no simulated player needs more than 140; the counter survives a reinstall.

##### 11.4 Prices, US dollars

| Pack | Crystals | Per 10+1 |
|---|---|---|
| $1.99 | 5 | $19.90 |
| $4.99 | 13 | $19.19 |
| $9.99 | 27 | $18.50 |
| $19.99 | 56 | $17.85 |
| $49.99 | 145 | $17.24 |
| $99.99 | 300 | $16.66 |

- First purchase of each size gives double.
- **Direct buy:** one pull for $1.99, 10+1 for $19.99, on every banner. Players can always buy a pull with money directly (18.4).
- **Monthly Card, $4.99:** 10 crystals now and 2 a day for 30 days.
- **Starter Pack, $4.99, once:** 30 crystals, a 5★ choice ticket, materials.
- A featured unit from nothing costs about **$91 to $109 on average** and **$212 to $253 at worst**. Show the worst case in pulls on the banner.

#### 23. Edge cases that apply

**Summon.** Connection drops after paying: the retry returns the same units. Banner ends between tap and arrival: refused, nothing charged. Crystals run out on another phone: refused, balance refreshed. Box full: mailbox. Rates changed while the screen was open: refused, screen reloads.
