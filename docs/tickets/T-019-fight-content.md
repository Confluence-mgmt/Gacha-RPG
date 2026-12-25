## T-019 First fight content and balance bot

**User:** A boss fight that is hard but fair

**Lane:** serial

**Read:** This file is enough. The spec sections 6.10, 6.3, 6.4, 7.4, 8, 21 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R5: Seconds from config become ticks: seconds x 30. Per-second amounts are applied on each unit's every 30th tick. 2x speed means two ticks per rendered step, never a different tick length

**Borrows:** none: uses the sim

**Owns:** `config/` `tools/balance/` `scripts/check.d/35-balance.sh` `shared/Game.Config/` `shared/Game.Config.Tests/` `sim/Game.Sim.FromConfig/` with its tests `server/Game.Server.Tests/Configs/TestConfig.cs` `tools/validator/LinkCheck.cs`

**Stays out of:** the rest of `sim/`

**Blocked by:** T-018, T-053

**Done when:**
1. u01 Kaeda, u02 Maren, u04 Bram and u05 Oriel have a full kit in config, at level 90 with the 7.4 budgets → `ConfigValidatorTests.ShippedConfigIsValid`
2. The Fire Giant Boss at Advanced, with 3 waves → `BalanceTests.FireGiantExists`
3. Health comes from target seconds x reference damage per second and is written by the tool, never by hand → `BalanceTests.HealthFromTime`
4. The bot clears each stage at its reference level within 20% of the target time → `BalanceTests.WithinTwentyPercent`
5. Hits and big attacks take the health share in the 6.10 table, give or take 2 points → `BalanceTests.HitShares`
6. The team makes 6 to 8 gauge each second → `BalanceTests.GaugeTarget`
7. Config can name `onlyElement` and `onlyRace` on an effect, u06 uses it, and the validator refuses an unknown one (R33) → `ConfigValidatorTests.OnlyElementOrRace`
8. Every action of a ranged or floating unit reaches 8 units or more, or the validator names it: otherwise the unit runs back and forth over midfield → `ConfigValidatorTests.RangedReach`
9. Stuns have long cooldowns: a team with every stun of the roster on automatic holds a boss less than 40% of the time (69% with three stuns every 5 s, measured in T-016) → `RosterTests.StunShare`

**Must-hold:** 3, 5

**Notes:** The four units cover attacker, supporter, breaker and healer. For the 6.10 rows below level 90, make stat-scaled copies of the same team. Equipment: three placeholder items each, inside the 5★ budget of section 8. From T-013: add two values to `/config` and its schema, and hand them to the sim: which slots "Arts damage up" covers (`ArtsDamageUpSlots`: all three Arts) and that "critical damage up" also works on a super critical (`CriticalDamageUpOnSuper`: on), ruling R29. Unset means off, so test that both are on. The schema takes a `minimumDamage` of at least 1. Killers are against a race only (spec 21): take the killer against an element out of the schema and `config/README.md`, or refuse it with a clear reason. Each enemy gets a body half-width in `/config` (T-018 uses it).

**From T-018:** `sim/Game.Sim.FromConfig` turns the config into rules and a fight; its test `EveryValueArrives` goes red for a value that nobody reads. These have no config key yet, give them one here: half the width of a body (everyone is a point until then), the places where a party starts, `onlyElement` and `onlyRace`, the two switches of R29 (fixed in `RulesFromConfig.cs`). A killer effect against an element is allowed by `config/README.md`, but the sim has none: take it out of the readme and refuse it when loading. A test keeps the work of a tick below about 8,600 units, so that the server replays 3 minutes in 300 ms; the worst measured is 7,464. There is no such limit in the game itself: let the bot print the highest one of every stage and refuse a stage above it. The validator lets an enemy with two skills without cooldown pass, but such a fight cannot start: refuse it when loading. Before you give bodies a width, settle how areas count: reach goes from edge to edge, areas are laid around centres. In the review, auto with "Arts for the boss only" lost all fights in the first wave with invented numbers, and won all without: look whether that holds for the real content.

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

##### 6.10 Difficulty numbers

Difficulty is set by time to kill, not by typing health values by hand. Enemy health = target seconds x the reference party's damage per second. The balance tool fills the real values into `/config`.

| Point in the game | Level | Unit ATK | Unit HP | Party damage per second |
|---|---|---|---|---|
| Chapter 1 start | 1 | 435 | 960 | 460 |
| Chapter 1 end | 15 | 823 | 1,816 | 1,850 |
| Chapter 2 middle | 30 | 1,238 | 2,733 | 3,550 |
| Chapter 3 middle | 45 | 1,654 | 3,649 | 5,500 |
| Chapter 3 end | 60 | 2,069 | 4,566 | 7,570 |
| Hard mode end | 70 | 2,346 | 5,178 | 9,360 |
| Giant Boss, Pro | 80 | 2,623 | 5,789 | 11,200 |
| Giant Boss, Awoken | 90 | 2,900 | 6,400 | 13,700 |

| Enemy | Seconds to kill | A normal hit takes | Big attack takes |
|---|---|---|---|
| Mob, 3 per wave | 8 for the wave | 3 to 5% of health | None |
| Elite | 15 | 6% | 20% |
| Story boss | 45 | 8% | 35% |
| Giant Boss Advanced, Pro, Awoken | 60, 90, 120 | 8%, 10%, 12% | 45%, 60%, 75% |
| Weekly Raid | 180 | 12% | 85% without protection |

For comparison, GS's Awoken giant bosses run 650,000 to 5,000,000 health, and late bosses have 1,000 DEF [GS]. Ours land at about 1,650,000.

**Done when:** golden tests pass; the same battle gives the same hash on iPhone, Android and server; the bot clears each story stage at the reference level within 20% of the target time.

##### 6.3 What a unit can do

| Action | Cost | Input | Typical power |
|---|---|---|---|
| Basic attack | None | Automatic | 100% |
| Skill | Cooldown, 10 to 18 s | Tap | 1,800 to 3,500% [GS] |
| Arts | 100 gauge | Swipe up | 15,000 to 30,000% [GS] |
| True Arts, Awoken units | 200 gauge | Swipe up twice | 30,000 to 100,000% [GS] |
| Super Arts, Ascended units | 300 gauge | Swipe up three times | 100,000 to 180,000% [OURS] |
| Equipment 1 to 3 | Own cooldown, 20 to 60 s | Tap the item, or drag it onto the column of an ally. Hold to read it (add-on C4) | Varies |

- Using a skill cancels the unit's basic attack in progress.
- Arts play a cut-in of 0.8 s. True Arts 1.2 s. Super Arts 2.0 s. In solo play the battle pauses for the cut-in. In co-op it does not pause, and only the caster sees the full cut-in.
- Cut-ins can be shortened or turned off in settings.

##### 6.4 The Arts gauge

Sources, in order of importance:

1. **Gauge per second from generator units and passives.** This is the heart of team building. Good GS teams aim for about 8 to 10 per second from 2 or 3 generators [GS].
2. **Ether orbs.** Hits drop yellow orbs. Each gives 10 gauge to a random living ally [GS]. One orb per 660% of attack power dealt [GS, older measurement]. A single action drops at most 5 [OURS]. Broken enemies drop none [CHECK].
3. **Direct gifts** from skills, Arts and equipment.

The gauge does **not** fill by itself over time, and does not fill from being hit [GS]. The maximum is 100, 200 once Awoken, 300 once Ascended.

**Generator categories, which stop everything from stacking** [GS]

`A`, `B`, `Skill`, `HP50` (allies at or above half health), `NoAilment`, `Fire`, `Water`, `Earth`, `Light`, `Dark`, `Human`, `Beast`, `God`, `Independent`.

- Two effects in the same category do not add. The one with the larger total gain wins. If equal, the later one wins.
- Effects in different categories add.
- `Independent` effects always add, even two copies from the same kind of unit.

**Targets by stage of the game** [OURS]: new team 1 to 2 per second, end of story 3 to 4, raid-ready 6 to 8.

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

#### 8. Equipment

- 3 slots per unit. **Each slot has a type and a star limit** [GS]. Types: Physical, Magic, Defense, Heal, Support.
- Example [GS]: starts Magic 5★, Heal 3★, Support 2★. At full Limit Break: Magic 5★, Heal 5★, Support 4★.
- An item goes only in a slot of its type with enough stars.
- Every item has an active ability with a cooldown, and small stats.
- Enhance to **level 10** with daily materials [GS]. Raises stats and the ability's strength.
- **Limit Break an item 10 times** with copies, or with a stone of its type [GS]. Only the cooldown changes: down 3% per break, so 30% at most [OURS].
- Get items from the equipment banner, Giant Bosses, events, and crafting after Chapter 1.
- Rarity power: 3★ is 60% of 5★, 4★ is 80%.

**5★ budget:** one of: 6,000 to 9,000% damage, a 25% team heal, 30% protection for 10 s, 10 gauge to all, or a strong 15 s debuff. Cooldown 30 to 40 s.

True Weapons, fused items and crests come after launch.

#### 21. Launch content list

| Type | Count | Notes |
|---|---|---|
| Units | 22, plus 1 event unit | Table below |
| Normal enemies | 18 | 6 bodies with 3 variants each |
| Story bosses | 3 | |
| Giant Bosses | 3 | Fire, Water, Dark |
| Raid bosses | 2 | Light, Earth |
| Backgrounds | 10 | 3 layers each, with small moving details |
| Equipment | 40 | 12 five-star, 16 four-star, 12 three-star |
| Story | 3 chapters | About 12,000 words, all original |
| Music, effects, voices | 12, 180, 128 | |

**Launch roster.** Ids are final. Names are working names of our own and change freely.

| Id | Working name | Tier | Element | Race | Type | Role | Gauge | Idea |
|---|---|---|---|---|---|---|---|---|
| u01 | Kaeda Voss | Ascended | Fire | Human | Phys | Attacker | | Stronger the longer the boss is Broken |
| u02 | Maren Sol | Ascended | Water | Spirit | Mag | Supporter | A | Main team generator |
| u03 | Veska Morrow | Ascended | Dark | Demon | Mag | Attacker | | Spends own health for super critical |
| u04 | Bram Aldergrave | Ascended | Earth | Beast | Phys | Breaker | | Break value doubles at 4 orbs |
| u05 | Oriel Dawnmere | Ascended | Light | God | Mag | Healer | NoAilment | Cleanses, then speeds up healthy allies |
| u06 | Tamsin Reyk | Ascended | Fire | Beast | Phys | Sub-attacker | Fire | Fire team engine |
| u07 | Dorrin Ashe | 5★ | Fire | Human | Phys | Defender | | Covers the weakest ally |
| u08 | Pell Quickwick | 5★ | Fire | Spirit | Mag | Attacker | | Burn specialist |
| u09 | Isolde Finn | 5★ | Water | Human | Mag | Healer | | Barrier healer |
| u10 | Garrick Tolm | 5★ | Water | Beast | Phys | Attacker | | Freeze, then heavy critical |
| u11 | Wren Hollis | 5★ | Earth | Human | Phys | Supporter | B | Second generator |
| u12 | Moss Oda | 5★ | Earth | Spirit | Mag | Sub-attacker | Earth | Resistance down |
| u13 | Cyra Vantage | 5★ | Light | Human | Phys | Breaker | | Cheap, fast break |
| u14 | Halden Rook | 5★ | Light | God | Mag | Attacker | | Demon killer |
| u15 | Sable Wick | 5★ | Dark | Demon | Mag | Supporter | HP50 | Generates while the team is healthy |
| u16 | Ravik Thane | 5★ | Dark | Human | Phys | Attacker | | Bleed stacks |
| u17 | Tilly Marsh | 4★ | Water | Human | Mag | Supporter | Skill | Early generator |
| u18 | Orsk | 4★ | Earth | Beast | Phys | Defender | | Taunt |
| u19 | Fenwick Pyre | 4★ | Fire | Human | Mag | Attacker | | Wide area |
| u20 | Lumi Hart | 4★ | Light | Spirit | Mag | Healer | | Simple heal |
| u21 | Dagny Crowe | 4★ | Dark | Human | Phys | Breaker | | Early break |
| u22 | Kip Barrow | 4★ | Earth | Human | Phys | Attacker | | Beast killer |
| e01 | Aster Vale | 5★, farmed | Light | Human | Phys | Sub-attacker | | First unit event |

Starters are u08 (Fire), u10 (Water) and u12 (Earth). Launch limited banners are u01, then u03, then u02, two weeks each. The off-banner list is u04, u05 and u06.

**Kit rule:** a skill, Arts or True Arts does one damage job and one team job. A True Arts text fits in two lines on a phone.

**Story brief.** The great bells that held the sky in place are going silent, and islands are falling. A bell-keeper's apprentice gathers fighters from islands that blame each other. Chapter 1: the first bell. Chapter 2: someone is silencing them on purpose. Chapter 3: that person was right about one thing. Short scenes, at most 12 lines, always skippable, with humor.
