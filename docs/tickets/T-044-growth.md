## T-044 Growing a unit

**User:** I take a unit from level 1 to Ascended

**Lane:** parallel

**Read:** This file is enough, with `server/README.md`. The spec sections 7.2, 7.3, 7.4, 7.5 are copied below. Rulings that apply:

- R9: Server and sim work of Phases 2 to 4 may start before the art gate
- R11: Strict mode: a reviewer and an attacker, both fresh. A real Postgres in the tests
- R15: The tier between 5 stars and Ascended is `awakened` in code and config, never `awoken`

**Borrows:** What is there: the change handler, sessions and test server of T-004, the config types of T-002. Look up how it is usually done before you write it (R19)

**Owns:** `server/Game.Server/Growth/` `server/Game.Server.Tests/Growth/` `shared/Game.Contracts/Growth/` `server/Game.Server/Migrations/0004_*.sql`

**Stays out of:** `config/`, `sim/`, `client/`, the folders of other features. `server/Game.Server/Hosting/` and `Data/`: a feature registers itself

**Blocked by:** T-043

**Done when:**
1. XP and stats give the exact numbers of 7.2 at levels 20, 40, 60, 70, 90 and 120 → `GrowthRulesTests.SpecNumbers`
2. One unit goes from level 1 to Ascended 120 with 7 breaks, and the costs add up to the config → `GrowthTests.WholeLadder`
3. Each step is refused with a reason when level, tier or goods are missing, and nothing is charged → `GrowthTests.RefusedChargesNothing`
4. A double tap gives one step → `GrowthTests.DoubleTap`
5. Evolving keeps the level. XP over the cap comes back as XP items → `GrowthTests.OverflowComesBack`
6. A locked, equipped or team unit cannot be used up, and the answer says why → `GrowthTests.BlockedUnits`
7. The stats the server works out are the ones the sim gets → `GrowthTests.SameAsSim`

**Already on main (PR 26):** the pure rules in `server/Game.Server/Growth/` with their tests. What is left: contract, service, storage and the attack review. The same duplicate used in two calls must be stopped by the service, under the lock. `LuckRules.Fuse` gets wired in here.

**Must-hold:** 4, 5

**Notes:** Read `server/README.md` first: it is the way every call that changes something works here (one change, one transaction, request ids, lock order, migrations). Every price, chance and limit comes from `/config`; is a value missing there, use it behind the config type and name it in the report, do not edit `config/`. Rules are pure C# without a database where possible, tested alone; the service around them is thin. Take the migration number given here. Migration number: 0004. Calls: `LevelUp`, `Evolve`, `Awaken`, `Ascend`, `LimitBreak`, `Boost`.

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

##### 7.2 Growth ladder

| Step | Needs | Gives | Tag |
|---|---|---|---|
| Level | XP from battles and XP units. Same element gives +50% XP | Stats | [GS] |
| Evolve | Current level cap, plus evolution materials | One more star and a higher cap. **Level is kept** | [GS] |
| Awaken | 5★ at its cap, plus boss fragments, or 150 Awoken Souls instead of fragments | True Arts, stats, better slots, cap 90 | [GS] |
| Ascend | Awoken at 90, Ascended-type unit, plus raid materials | Super Arts, 300 gauge, cap 120, Limit Break up to 7 | [GS], amounts [OURS] |
| Limit Break | A duplicate or a Limit Break Stone, 5 times | Stats, slots, more boost room, Luck adds up | [GS] |
| Stat Boosts | Boost items | ATK +3, DEF +3, HP +7 each. King versions +9, +9, +22 | [GS] |

**Level caps** [OURS where GS sources disagree]: 3★ 40, 4★ 60, 5★ 70, Awoken 90, Ascended 120. Levels above 90 come only from battles, not XP units [GS].

**XP to go from level L to L+1:** `floor(40 x L^1.6)`. Total to reach 20: 34,742. To 40: 217,847. To 60: 632,104. To 70: 946,706. To 90: 1,827,284. To 120: 3,874,638.

**Stat at level L:** `base90 x (0.15 + 0.85 x (L - 1) / 89)`, continued in a straight line to 120.

**Limit Break bonus:** +4% to all stats each. **Stat Boost room at 5 breaks:** HP 1,000, ATK 375, DEF 375. It starts at 40% of that and rises 12 points per break. **Ascension:** +10% to all stats.

##### 7.3 Costs

| Step | Cost [OURS] |
|---|---|
| Evolve 3★ to 4★ | 10 small and 5 medium element materials, 20,000 gold |
| Evolve 4★ to 5★ | 15 medium and 5 large, 60,000 gold |
| Awaken | 30 Awoken Souls, 5 fragments from the Giant Boss assigned to that unit, 200,000 gold |
| Ascend | 60 Awoken Souls, 10 Weekly Raid cores, 500,000 gold |

##### 7.4 Stat budgets at level 90

| Role | HP | ATK | DEF |
|---|---|---|---|
| Attacker | 6,000 | 3,100 | 2,200 |
| Sub-attacker | 6,300 | 2,800 | 2,350 |
| Supporter | 6,500 | 2,500 | 2,500 |
| Healer | 6,800 | 2,400 | 2,600 |
| Breaker | 6,700 | 2,700 | 2,600 |
| Defender | 7,600 | 2,200 | 3,100 |

4★ units reach 85% of these at their evolved cap. A kit may move up to 8% between stats.

##### 7.5 Duplicates are never wasted

Below 5 breaks (7 for Ascended): a break, and Luck adds. Above that: 1 **Dupe Token** from a 4★, 10 from a 5★, 50 from an Ascended. The Token shop sells a Limit Break Stone for 50, and a 5★ choice ticket for 150.

**Done when:** a new unit can be taken to its final form through real screens with every cost charged by the server, and no step can be repeated by tapping twice.

#### 23. Edge cases that apply

**Growth.** Fusing a locked, equipped or team unit: blocked with the reason. Level overflow: extra XP is returned as XP items. Double tap: one upgrade.
