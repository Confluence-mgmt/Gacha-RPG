## T-002 Config: schemas, loader, validator

**User:** Every number in the game can be changed without touching code

**Lane:** parallel

**Read:** This file is enough. The spec sections 17.1, 6.1, 6.2, 6.3, 6.4, 6.5, 6.7, 6.8, 6.9, 15.9 and the laws are copied below. Rulings that apply:

- R2: Real units use the ids of section 21 (`u01` ... `e01`). `u_fire_attacker_01` in 15.6 and 17.1 is a format example. Section 21 says "Ids are final"
- R3: Unity 6000.3.31f1, .NET SDK 10.0.405, MagicOnion 7.12.0, LogicLooper 1.7.0, MasterMemory 4.0.0, Npgsql 11.0.0. A MagicOnion call was run on .NET 10 before choosing. No previews
- R4: Code shared with Unity (`/sim`, `/shared`) is netstandard2.1 and C# 9, because that is what Unity 6.3 compiles
- R7: Each ticket adds its own file in `scripts/check.d/`. Nobody edits `scripts/check.sh`

**Borrows:** MasterMemory (MIT) for tables, a maintained JSON Schema library for validation (check its licence, some are paid)

**Owns:** `config/` `shared/Game.Config/` `shared/Game.Config.Tests/` `tools/validator/` `scripts/check.d/20-config.sh`

**Stays out of:** `strings/` (T-005), `sim/` (T-003)

**Blocked by:** none

**Done when:**
1. All 20 files of 17.1 exist with a JSON schema, and the validator passes on them → `ConfigValidatorTests.ShippedConfigIsValid`
2. Broken link between files, chances not adding to 10,000, an item nobody can earn, an action without art: each refused with file, id and reason → `ConfigValidatorTests.RefusesEachBrokenCase`
3. Every number of sections 6.1 to 6.9 is in `combat`, `status` or `bosses` under a named key. None is only in code → `ConfigValidatorTests.CombatNumbersMatchSpec`
4. A bad upload is refused and the last good version stays → `ConfigStoreTests.BadUploadKeepsLastGood`
5. Two versions load side by side, so a battle can be replayed with its own version → `ConfigStoreTests.OldVersionStillLoads`
6. The two JSON examples of 17.1 load without a change → `ConfigValidatorTests.SpecExamplesLoad`

**Must-hold:** 1, 5

**Notes:** Placeholder art satisfies the art check through an explicit `"placeholder": true`, which the Phase 8 finish line forbids. Percentages are whole basis points, times are whole ticks or milliseconds. Schemas for systems that come later (shop, arena, raids and so on) stay small: only what 17.1 names.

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

##### 17.1 Config files

`units`, `skills`, `effects`, `equipment`, `enemies`, `stages`, `bosses`, `banners`, `drops`, `growth`, `energy`, `shop`, `missions`, `events`, `arena`, `raids`, `status`, `combat`, `regions`, `flags`.

Each has a JSON schema. The validator also checks links between files, that chances add to exactly 10,000 basis points, that every item can be earned, and that every action has art.

Config is versioned. The app downloads the current version at start. A battle records the version it used and is replayed with that version.

```json
{
  "id": "u_fire_attacker_01",
  "stars": 5,
  "tier": "ascended",
  "element": "fire",
  "race": "human",
  "damageType": "physical",
  "role": "attacker",
  "movement": "dash",
  "stats90": { "hp": 6000, "atk": 3100, "def": 2200 },
  "slots": [
    { "type": "physical", "start": 5, "max": 5 },
    { "type": "support", "start": 3, "max": 5 },
    { "type": "defense", "start": 2, "max": 4 }
  ],
  "skill": "s_f01",
  "arts": "a_f01",
  "trueArts": "t_f01",
  "superArts": "x_f01",
  "passives": ["p_f01a", "p_f01b", "p_f01c"],
  "gauge": null
}
```

```json
{
  "id": "banner_launch_limited",
  "kind": "limited",
  "featured": "u_fire_attacker_01",
  "ratesBp": { "ascended": 160, "star5": 540, "star4": 9300 },
  "softFrom": 60,
  "softStepBp": 600,
  "hardAt": 70,
  "featuredShareBp": 5000,
  "carryGroup": "limited_units",
  "crystalsSingle": 5,
  "crystalsMulti": 50,
  "multiCount": 11,
  "multiFloor": "star5"
}
```

##### 6.1 Shape

- Real time, side view. On screen: enemies on the left, the party on the right, facing left [GS] (add-on C2). The sim keeps its own coordinates, the client mirrors the view.
- **4 units, all yours.** There is no borrowed fifth unit [GS].
- Usually 3 waves, with the boss in the last [GS]. Config allows 1 to 5.
- Skills are fully charged at the start of every wave [GS].
- Defeat offers Continue: 5 crystals, full heal, price never rises. Continuing fails the stage's bonus goals.

##### 6.2 Movement and reach

- **The player never moves units** [GS]. Each unit follows its own movement style.
- The field is 20 units wide and 4 deep. Depth matters: an attack hits what its area covers, so an enemy on another row can be missed [CHECK].
- Styles: `melee` (walks to reach, returns), `dash` (jumps in, strikes, jumps out), `ranged` (holds 8 to 12 units away), `float` (ranged, ignores ground areas).
- Units pick the nearest enemy. If tied in distance, the lowest slot number.
- Attack area types: `single`, `line` (full width, 1 deep), `box` (width and depth given), `all`.
- Large bosses can push the party back. Units recover their position within 1 second.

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

##### 6.5 Damage formula

Sourced from the main Japanese GS wiki and checked against its own examples [GS].

```
A        = ATK after buffs = baseATK x (1 + sum of ATK up - ATK down)
attack   = A x 700 / (3500 + A)
D        = DEF after buffs x (1 - ignoreDEF)
defense  = 1 - D / (5000 + D)            critical hits: defense = 1
damage   = attack x defense
         x skillRate
         x (1 + sum of damage-dealt bonuses)
         x (1 + sum of damage-taken bonuses - sum of reductions)
         x critical x element x broken x content
result   = round down, minimum 1
```

**Buckets.** Bonuses inside a bucket add. Buckets multiply.

| Bucket | Contains |
|---|---|
| ATK | ATK up, ATK down |
| Damage dealt | Damage up, magic or physical damage up, element damage up, Arts damage up, killer bonuses [CHECK for killers] |
| Damage taken | Damage taken up, resistance down, bleed, minus mitigation and resistance up |

**Multipliers**

| Name | Value |
|---|---|
| Critical | x1.25 and ignores DEF [GS] |
| Super critical | x3.0 and ignores DEF [GS]. Only when an effect grants super critical |
| Critical damage up | Adds to the critical value: 1.25 + bonus [CHECK] |
| Element advantage, disadvantage, neutral | x1.2, x0.8, x1.0 [GS] |
| Broken target | x1.25 [GS]. One English source says 1.3. Config value |

Critical chance is the attacker's rate minus the target's critical resistance, kept between 0 and 100%. The element used is the **skill's** element, not the unit's [GS].

**Whole-number order.** Compute `attack` in thousandths, then apply each multiplier in the order printed, dividing by 10,000 after each and rounding down. Round to whole damage only at the end.

**Golden tests, no DEF, 100% rate**

| ATK | ATK up | attack in thousandths | Damage |
|---|---|---|---|
| 5000 | 0% | 411,764 | 411 |
| 5000 | 50% | 477,272 | 477 |
| 5000 | 100% | 518,518 | 518 |

DEF 1,000 must let 83.33% through. Damage taken up 30% with magic damage up 20% must give x1.56. Damage dealt up 30% with magic damage up 20% must give x1.50.

##### 6.7 Break and the boss gauge

- Bosses have a **break bar** separate from health. Every action has its own break value: skills 600 to 1,800, Arts 1,000 to 3,000, True Arts 2,000 to 4,000, equipment 0 to 1,500 [GS].
- At zero the boss is **Broken for 10 seconds**, cannot act, and takes more damage. The bar then refills.
- Bosses also fill **5 orbs** over time. At 5 orbs they cast their big attack [GS]. Breaking the boss or hitting it with Paralysis, Freeze or Faint cancels the cast and empties the orbs.
- Base orb time is 5 seconds each. The big attack shows a 2-second warning.
- Some bosses take damage only while Broken, or only from one kind of damage. This is how bosses become puzzles.

##### 6.8 Status effects

The effect kinds are [GS]. Durations and strengths are [OURS].

| Effect | What it does | Default |
|---|---|---|
| Poison | Damage each second | 1% of max health, 10 s. Bosses: 200% of caster attack |
| Burn | Damage each second | 150% of caster attack, 10 s |
| Paralysis | Cannot act | 5 s |
| Freeze | Cannot act | 5 s |
| Faint | Cannot act. No unit resists it | 4 s |
| Seal | Cannot use skills | 10 s |
| Curse | Cannot use equipment | 10 s |
| Blind | 30% of attacks miss | 10 s |
| Disease | Healing received halved | 15 s |
| Bleed | Takes 3%, 6% or 9% more damage at level 1, 2, 3 | Does not time out |

- Chance to land = effect chance minus target resistance.
- Bosses gain 50% resistance to the same stun for 20 seconds after it lands, so nobody can lock a boss forever [OURS].
- A buff states whether it can stack. If not, the newest replaces the old [GS].
- Barriers absorb a fixed total amount [GS]. Cover redirects an ally's hits to the defender [GS].

##### 6.9 Auto play

- Each unit has a setting for Skill, Arts and each equipment item: **On, Boss only, Off** [GS]. New units start on Boss only.
- **Rules list:** up to 5 "if this, do that" rules per unit at launch. GS allows 20. The top rule wins. Conditions: enemy Broken, orbs at least N, own health under X%, any ally under X%, own gauge at least N, wave number, enemy count.
- Speed is 1x or 2x in solo. Co-op is 1x.
- **Auto-advance:** a cleared story or farming stage can repeat or continue to the next by itself, with cutscenes skipped, until energy runs out or the team loses [GS].

##### 15.9 Working names

Code and config use plain ids that players never see: `ether`, `arts`, `true_arts`, `boost_atk`. Display names live only in `/strings/names.en.json`. While we build, that file uses the GS terms. In Phase 9 one ticket replaces the file. A test then fails the build if any word on the banned list appears in text, images or audio that a player or store reviewer can see or hear, including the store page.

**Banned list:** Grand Summoners, Battle Ether, True Arts, Super Arts, Awoken, Awakening Soul, Dream Awakening, Summoners' Road, Rainbow Gem, Soulgem, Tasmon, Kilmon, Tufmon, Defmon, Golcat, Metal Chicken, Crest Palace, Lucky Apple, True Weapon, Alchemy Stone, Secret Weapon.

Plain genre words such as skill, arena, raid, luck, limit break, evolve and energy stay.

#### 23. Edge cases (each one becomes a test)

**Config.** Bad config upload: validator refuses it and the last good version stays. A unit is removed from banners: owned copies always keep working.
