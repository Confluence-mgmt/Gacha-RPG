# Fragments of Infinity: Official Build Specification

Version 3.0, 25 December 2026. This one file replaces GACHA_RPG_BUILD_SPEC.md, MVP_BUILD_PLAN.md and PROJECT_RULES.md. Delete those three. Where an older file disagrees with this one, this one is right.

---

## 0. How to read this file

**Goal.** Take the project from an empty folder to a finished, animated game on the founder's phone, approved by the App Store and ready for players.

**Every rule carries a tag that says how sure we are.**

| Tag | Meaning | What an agent does with it |
|---|---|---|
| [GS] | Sourced fact about Grand Summoners (GS), from the player wikis in section 24 | Build it as written |
| [OURS] | Our own design choice or starting number | Build it. The number may be tuned in config |
| [CHECK] | Believed true, not proven | Build it behind a config value. It is on the founder's in-game checklist in section 22 |

**Order of authority.** Section 1 (founder decisions), then section 2 (laws), then the section for the system being built, then section 20 (phases).

**For the orchestrator.** Every ticket quotes the exact section numbers it implements and copies the "Done when" tests that apply to it. A worker who has read only its ticket must have every number it needs.

**Contents**

1. Decisions already made
2. Laws
3. Tech stack
4. Architecture
5. The player's path
6. Combat
7. Units and growth
8. Equipment
9. Summoning
10. Luck and drops
11. Economy
12. Game modes
13. Co-op raids, friends and guilds
14. Screens and controls
15. Art and animation pipeline
16. Audio
17. Data and server API
18. Money, accounts and age rules
19. Testing and quality
20. Build phases, zero to App Store
21. Launch content list
22. Founder's checklist
23. Edge cases
24. Sources and evidence

---

## 1. Decisions already made

| # | Decision | By |
|---|---|---|
| D1 | Build the systems 1:1 with GS, with GS terms as working names. Names, and any numbers the founder wants changed, are swapped in the polish phase before anyone outside the team gets the game (15.9, Phase 9) | Founder |
| D2 | All characters, art, story, music, sound and screen designs are ours from day one | Founder |
| D3 | The gacha is ours, not GS's. The featured unit costs 60 pulls on average | Founder |
| D4 | 4-player raids with friends and guild are the main endgame. Arena and bosses sit beside them | Founder |
| D5 | Art and animation are made by agents with AI tools, matching GS quality, with no paid artists | Founder. Proven or changed at the art gate, Phase 1 |
| D6 | Standard banner sells Awoken units. Limited banners sell Ascended units | Founder |
| D7 | Unity client and one C# server, sharing one combat library | Research, section 3 |
| D8 | Units move by themselves. The old "three lanes the player repositions between" is deleted. It was wrong | Research, 6.2 |
| D9 | Ascension ships at launch, because D6 sells it. Dream Awakening waits until after launch | Follows from D6 |
| D10 | A light guild ships at launch | Follows from D4 |
| D11 | Money rules are eight automated tests (18.2), not a heavier process | This spec |

---

## 2. Laws

Breaking one of these makes the game wrong, not just unfinished. Each has an automated test.

1. **The server decides everything of value.** Rolls, drops, currency, ownership, battle results. The phone shows and asks.
2. **Combat code exists once.** `Game.Sim` runs in the app and on the server. Nobody writes a second version.
3. **Same input, same result.** The same seed and the same player inputs give the same battle on every device.
4. **No balance number in code.** Every tunable number lives in `/config` and is checked by a validator.
5. **Nothing is granted or charged twice.** Every request that changes something carries a request id. A repeat returns the first answer.
6. **The odds shown are the odds rolled.** The odds screen and the roller read the same config. A test proves it.
7. **No GS files, ever.** No GS art, sound, story text, screenshots or extracted data in the repo, in AI prompts, or as AI reference images. GS terms are allowed only in the strings file, until Phase 9.
8. **Every generated asset has a record.** Tool, model, prompt, date, licence terms, and what a person changed (15.8).

---

## 3. Tech stack

### 3.1 What Grand Summoners uses, and what we take from it

| Topic | What the evidence shows | Certainty |
|---|---|---|
| Client | NextNinja, the GS developer, hires programmers for Unity and C#. No page found names the engine of GS itself, and one older NextNinja post also lists cocos2d-x | High for the studio, medium for GS |
| Server | Python, SQL database plus key-value store, Linux, AWS. The post places hires on the GS teams, among others | High |
| Battle characters, early | Pixel parts on Spine bones, with hand-drawn pixels filling the gaps | High, studio interview |
| Battle characters, final | **They dropped the bones and animate frame by frame.** The producer said the bone method did not suit mass production | High, studio talk |
| Effects | Made separately and laid over the character, with a detailed timeline for each skill | High, same talk |
| Style source | The first character took about half a year of trial and error. All later battle art is based on him | High, same talk |

**What we copy:** Unity, C#, frame-by-frame characters, separate effects, one master character that sets the style.

**What we improve:** their server is Python, so it cannot run the C# combat code. Ours is C#, so it can. That gives us cheat-proof battles, raids and Arena from one codebase.

### 3.2 The stack

| Part | Choice | Why |
|---|---|---|
| Engine | **Unity 6.3 LTS**, URP 2D | The studio's own engine family. Supported until December 2027. Mature store, purchase and device support |
| Later upgrade | Unity 6.7 LTS, considered once at the start of Phase 9 | Reported as released this month. Too new to start on |
| Language | C# everywhere | One language, shared code |
| Combat | `Game.Sim`, a plain .NET Standard 2.1 library with no Unity references | Runs in the app and on the server |
| Server | **.NET 10 LTS**, ASP.NET Core | Supported until 14 November 2028 |
| Networking | **MagicOnion 7** with YetAnotherHttpHandler on the phone | MIT licence. Built for Unity with .NET servers. Normal calls and live rooms in one tool. Supports iOS and Android builds |
| Live battle loop | **LogicLooper** (MIT), same authors | Made for server game loops |
| Game data | **MasterMemory** (MIT), built from `/config` | Fast typed tables in app and server |
| Database | PostgreSQL | Transactions protect currency |
| Cache | None at launch | Add Redis only when a second battle server is needed |
| Hosting | One container and one managed Postgres on AWS | GS's cloud. Simple to start |
| Purchases | Unity IAP 5, verified on our server with Apple and Google | Section 18 |
| Text and UI | UI Toolkit for menus, uGUI for the battle overlay | Text files that agents can read and edit |
| Animation playback | Our own small frame player over sprite atlases | Matches GS's method. No licence |
| Effects | Unity Particle System, sprite flipbooks and shaders | Runs on phones. Effekseer is a Phase 1 option (15.5) |

### 3.3 What we rejected

- **Nakama and Hiro (the old plan).** Nakama's server runs Go, Lua and TypeScript, so combat would have to be written twice. Hiro is a paid yearly licence with no public price.
- **Godot.** Easier for agents to edit, but weaker on store and purchase support, and it leaves the studio's proven path. If the Unity agent workflow fails the Phase 0 test, raise it as a founder decision.
- **Spine as the main method.** GS itself moved away from bones. It stays as fallback C in 15.7. Spine Professional listed at $449, on sale for $379 on 23 December 2026.

---

## 4. Architecture

### 4.1 Repository

```
/client            Unity project
  /Assets/Game     our code, one assembly per feature folder
  /Assets/Art      imported atlases and effects only
/sim               Game.Sim (combat) and Game.Sim.Tests
/shared            Game.Contracts: API types used by app and server
/server            Game.Server (API and live rooms) and Game.Server.Tests
/config            all game data as JSON, with JSON schemas
/strings           names.en.json and text.en.json, the only home of display text
/art-src           masters, prompts, raw clips, asset records (Git LFS)
/tools             config validator, balance simulator, art pipeline, bot player
/docs              this file and the work notes
```

### 4.2 Unity rules for parallel agents

- Force Text serialization and Visible Meta Files are on. Every `.meta` file is committed with its asset.
- One git worktree per agent. `Library/` is never committed.
- **Scenes, prefabs and shared assets have one owner at a time.** Only integration tickets touch them.
- There are four scenes: Boot, Home, Battle, ArtLab. Everything else is built from code, UI files and config, so most tickets only add new files.
- Each feature folder has its own `.asmdef`.
- Logic lives in plain C# classes with tests. MonoBehaviours stay thin.
- Use Unity's official command line tool and its built-in MCP mode first. Community bridges are a fallback.

### 4.3 The combat library

- **30 ticks per second.** Rendering runs at 60 frames per second and blends between ticks.
- **Whole numbers only.** `long` and `int`. Percentages are basis points (10,000 = 100%). Positions are 1/1000 of a field unit. No `float`, `double`, `DateTime`, `System.Random`, LINQ over unordered sets, or `Dictionary` iteration. A build check rejects them.
- **Random numbers** use PCG32 with four separate streams, all derived from the battle seed: crit, status, ether, enemy choices.
- **Interface:** `Battle.Create(config, setup, seed)`, `Step(inputs)`, `StateHash()`, `Events`.
- **Inputs:** `{tick, playerSlot, unitSlot, action, targetSlot}` where action is `Skill`, `Arts`, `TrueArts`, `SuperArts`, `Equip1` to `Equip3`, or `SetAuto`.
- The app draws from `Events`. It never computes damage.

**Order inside one tick:** 1) apply inputs, 2) auto rules, 3) enemy choices, 4) movement, 5) actions reaching their hit frame, 6) damage and break, 7) ether orbs, 8) status and buff timers, 9) gauge gain per second, 10) deaths and revives, 11) wave or battle end, 12) state hash.

Ties resolve by side (players first), then slot number.

### 4.4 Who runs the battle

| Mode | Runs live on | Proven by |
|---|---|---|
| Story, farming, solo bosses | Phone | Phone sends seed id and input log. Server replays it, then grants |
| Arena | Phone | Same |
| Co-op raids | **Server** | Server is the battle. Phones send inputs and draw snapshots |

A replay must finish in under 300 ms of server time for a 3-minute battle.

### 4.5 Live rooms

- Phones send inputs. The server runs 30 ticks per second and sends a snapshot 10 times per second, plus every event at once.
- Phones draw 150 ms behind the server and blend. A tapped button animates immediately and is corrected if the server refuses it.
- Target: playable at 250 ms round trip with 5% packet loss.

---

## 5. The player's path

This is the product. Every phase makes more of it real.

### 5.1 First session, target 12 minutes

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

### 5.2 What unlocks, and when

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

### 5.3 Why they come back

| When | Reason |
|---|---|
| Day 2 | 5★ choice ticket for finishing the day 1 mission list. Said out loud at the end of day 1 |
| Days 1 to 7 | Story costs no energy [GS]. A 7-day login track ends in 30 crystals |
| Week 1 | First Awakening, aimed at day 5 or 6 for a daily player |
| Week 2 | Weekly Raid opens. The guild has a shared weekly goal |
| Every 2 weeks | New limited unit and event |
| Every month | Arena season, new raid boss rotation |

### 5.4 A normal day, 15 to 25 minutes

Claim login. Spend energy on the current goal with auto-advance. One or more co-op bosses with friends. Arena tries. Collect daily missions. One clear next goal is always shown on Home.

---

## 6. Combat

### 6.1 Shape

- Real time, side view. Players' units on the left, enemies on the right [GS].
- **4 units, all yours.** There is no borrowed fifth unit [GS].
- Usually 3 waves, with the boss in the last [GS]. Config allows 1 to 5.
- Skills are fully charged at the start of every wave [GS].
- Defeat offers Continue: 5 crystals, full heal, price never rises. Continuing fails the stage's bonus goals.

### 6.2 Movement and reach

- **The player never moves units** [GS]. Each unit follows its own movement style.
- The field is 20 units wide and 4 deep. Depth matters: an attack hits what its area covers, so an enemy on another row can be missed [CHECK].
- Styles: `melee` (walks to reach, returns), `dash` (jumps in, strikes, jumps out), `ranged` (holds 8 to 12 units away), `float` (ranged, ignores ground areas).
- Units pick the nearest enemy. If tied in distance, the lowest slot number.
- Attack area types: `single`, `line` (full width, 1 deep), `box` (width and depth given), `all`.
- Large bosses can push the party back. Units recover their position within 1 second.

### 6.3 What a unit can do

| Action | Cost | Input | Typical power |
|---|---|---|---|
| Basic attack | None | Automatic | 100% |
| Skill | Cooldown, 10 to 18 s | Tap | 1,800 to 3,500% [GS] |
| Arts | 100 gauge | Swipe up | 15,000 to 30,000% [GS] |
| True Arts, Awoken units | 200 gauge | Swipe up twice | 30,000 to 100,000% [GS] |
| Super Arts, Ascended units | 300 gauge | Swipe up three times | 100,000 to 180,000% [OURS] |
| Equipment 1 to 3 | Own cooldown, 20 to 60 s | Tap the item | Varies |

- Using a skill cancels the unit's basic attack in progress.
- Arts play a cut-in of 0.8 s. True Arts 1.2 s. Super Arts 2.0 s. In solo play the battle pauses for the cut-in. In co-op it does not pause, and only the caster sees the full cut-in.
- Cut-ins can be shortened or turned off in settings.

### 6.4 The Arts gauge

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

### 6.5 Damage formula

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

### 6.6 Elements

Fire beats Earth. Earth beats Water. Water beats Fire. Light and Dark beat each other [GS, confirmed by several sources]. Neutral is neither strong nor weak, and only attacks and enemies can be Neutral.

### 6.7 Break and the boss gauge

- Bosses have a **break bar** separate from health. Every action has its own break value: skills 600 to 1,800, Arts 1,000 to 3,000, True Arts 2,000 to 4,000, equipment 0 to 1,500 [GS].
- At zero the boss is **Broken for 10 seconds**, cannot act, and takes more damage. The bar then refills.
- Bosses also fill **5 orbs** over time. At 5 orbs they cast their big attack [GS]. Breaking the boss or hitting it with Paralysis, Freeze or Faint cancels the cast and empties the orbs.
- Base orb time is 5 seconds each. The big attack shows a 2-second warning.
- Some bosses take damage only while Broken, or only from one kind of damage. This is how bosses become puzzles.

### 6.8 Status effects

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

### 6.9 Auto play

- Each unit has a setting for Skill, Arts and each equipment item: **On, Boss only, Off** [GS]. New units start on Boss only.
- **Rules list:** up to 5 "if this, do that" rules per unit at launch. GS allows 20. The top rule wins. Conditions: enemy Broken, orbs at least N, own health under X%, any ally under X%, own gauge at least N, wave number, enemy count.
- Speed is 1x or 2x in solo. Co-op is 1x.
- **Auto-advance:** a cleared story or farming stage can repeat or continue to the next by itself, with cutscenes skipped, until energy runs out or the team loses [GS].

### 6.10 Difficulty numbers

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

---

## 7. Units and growth

### 7.1 What a unit is

Stars (4★ or 5★ when summoned), element, **race** (Human, Beast, God, Demon, Spirit), **damage type** (Physical or Magic), role (Attacker, Sub-attacker, Supporter, Healer, Defender, Breaker), movement style, gauge category if it generates, three equipment slots with types, 2 passives at first and 1 more when Awoken.

Races and damage types matter: equipment, buffs and killer bonuses all use them.

### 7.2 Growth ladder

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

### 7.3 Costs

| Step | Cost [OURS] |
|---|---|
| Evolve 3★ to 4★ | 10 small and 5 medium element materials, 20,000 gold |
| Evolve 4★ to 5★ | 15 medium and 5 large, 60,000 gold |
| Awaken | 30 Awoken Souls, 5 fragments from the Giant Boss assigned to that unit, 200,000 gold |
| Ascend | 60 Awoken Souls, 10 Weekly Raid cores, 500,000 gold |

### 7.4 Stat budgets at level 90

| Role | HP | ATK | DEF |
|---|---|---|---|
| Attacker | 6,000 | 3,100 | 2,200 |
| Sub-attacker | 6,300 | 2,800 | 2,350 |
| Supporter | 6,500 | 2,500 | 2,500 |
| Healer | 6,800 | 2,400 | 2,600 |
| Breaker | 6,700 | 2,700 | 2,600 |
| Defender | 7,600 | 2,200 | 3,100 |

4★ units reach 85% of these at their evolved cap. A kit may move up to 8% between stats.

### 7.5 Duplicates are never wasted

Below 5 breaks (7 for Ascended): a break, and Luck adds. Above that: 1 **Dupe Token** from a 4★, 10 from a 5★, 50 from an Ascended. The Token shop sells a Limit Break Stone for 50, and a 5★ choice ticket for 150.

**Done when:** a new unit can be taken to its final form through real screens with every cost charged by the server, and no step can be repeated by tapping twice.

---

## 8. Equipment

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

---

## 9. Summoning

Rolled on the server. This is the one system that is deliberately not GS.

### 9.1 Limited banner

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

### 9.2 Standard banner

Awoken-type 5★ units 7%, 4★ 93%. The last pull of every 10+1 is 5★. After 60 pulls the player picks any one unit from the pool, once per account.

### 9.3 Equipment banner

Limited 5★ 3.0%, 4★ 20%, 3★ 77%. From pull 33 the 5★ chance rises 8 points per pull, and pull 40 is guaranteed. Half featured, then guaranteed, with carry-over. Average 33, worst case 80. Costs the same as units.

### 9.4 Rules

- The banner screen shows the full odds table, the current chance, the counter, and whether the next one is guaranteed.
- Paid and free crystals have identical odds.
- Off-banner Ascended results come from a fixed list shown on the banner.
- If the box is full, units go to the mailbox.
- The reveal can be skipped. Its colors never lie about the result.

**Done when:** a test rolls 1,000,000 pulls through the real server code and lands within 0.05 points of every shown rate; no simulated player needs more than 140; the counter survives a reinstall.

---

## 10. Luck and drops

Luck is about loot, not power [GS].

**Extra drop slots from the highest Luck in the party**

| Luck | Extra slots |
|---|---|
| 1 to 99 | That percent chance of 1 |
| 100 | 2 |
| 120, 140, 160, 180, 200 | 3, 4, 5, 6, 7 |
| 250 | 8 |
| 300 | 9 |

- Caps [GS]: 3★ 60, 4★ 80, farmed 5★ 120, summoned 5★ 300. Summoned units start with 1 to 5 Luck.
- Fusing duplicates adds their Luck together. Luck Gems add 1.
- **Co-op:** the host's Luck counts up to 300, each guest's up to 100. The room's slots add up, to 15 at most [GS]. Everyone in the room gets the same Luck drops. Normal drops are rolled separately per player.
- Sources disagree about 80 to 99 Luck. An older English guide says 80 guarantees one drop [CHECK].

Every drop table has a public page in the game with real percentages. After 20 clears of a boss without its main item, the next clear gives it [OURS].

---

## 11. Economy

### 11.1 Currencies at launch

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

### 11.2 Energy

- 1 point every **3 minutes** [GS]. Cap 60 at rank 1, plus 1 per rank, up to 160. Rank up refills it.
- Story stages cost 5 to 12. Farming 10. Giant Boss 15 to 25.
- **The story is free for an account's first 7 days** [GS]. Joining co-op is always free [GS]. A failed co-op battle refunds the host.
- One refill of 60 costs 3 crystals, up to 3 a day.

### 11.3 Free crystals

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

### 11.4 Prices, US dollars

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

### 11.5 Economy test

`/tools/economy` simulates 1,000 players a day for 90 days in four types: free casual, free daily, card buyer, big spender. It fails if any currency can only grow, if a free daily player cannot Awaken a unit by day 7 or clear Weekly Raid level 1 by day 21, or if free monthly crystals leave 200 to 240.

---

## 12. Game modes

| Mode | At launch | Details |
|---|---|---|
| Story | 3 chapters, 10 stages each, Normal and Hard | 60 stages. 3 bonus goals each, worth 1 crystal per goal |
| Daily stages | XP, gold, evolution, equipment materials | Element changes by weekday, all on weekends [GS] |
| Giant Bosses | 3 bosses, Advanced, Pro, Awoken | Solo or co-op. Drop fragments and strong equipment [GS] |
| Weekly Raid | 1 boss a week, 5 levels | Co-op endgame, section 13 |
| Arena | Attack other players' teams | 12.1 |
| Events | 2 templates | 12.2 |

### 12.1 Arena

- You fight another player's team, run by the auto rules. No live connection needed.
- **5 tries stored, one back every 30 minutes** [GS]. No energy.
- Beginner: 10 wins to leave, losses cost nothing [GS]. Fighter: ranks H to SS, win a badge, lose a badge [GS]. Master: rating and a monthly table.
- Damage and healing are reduced so fights last 40 to 90 seconds: damage 60%, healing 80%.
- No duplicate units in a team [GS].
- Defense teams are saved copies. Editing a team never changes a fight in progress.
- The season resets monthly. Medals buy Limit Break Stones at 700 [GS], energy items and Awoken Souls.
- With few players online, fill the list with house teams built by us and marked as such.

### 12.2 Event templates

1. **Unit event.** Farm one free unit to full Limit Break over 14 days. Four levels plus a co-op boss.
2. **Collection event.** Farm currency from any mode and spend it in a shop. The last item is unlimited gold so nothing is wasted.

An event is only config and art. Publishing one needs no app update.

### 12.3 After launch, in this order

1. Battle Pass and ranking events. 2. Story chapter 4. 3. Dream Awakening and its element road mode. 4. Crests. 5. True Weapons. 6. Food. 7. Tower. 8. Idle expeditions. 9. Large raids with two teams per player.

**Content promise after launch:** one new unit and one event every 14 days. GS ships new content about every 11 days. The art pipeline must produce a finished unit in less time than that before launch is approved (Phase 8).

---

## 13. Co-op raids, friends and guilds

This is the main endgame.

### 13.1 Rooms

- Always 4 units in the battle [GS]: 4 players bring 1 each. 3 players: the host brings 2. 2 players: 2 each. Alone: 4.
- The host picks the boss and pays the energy. Guests pay nothing [GS]. Failure costs nothing [GS].
- Room types: Friends, Guild, Public, and a 6-character code.
- Flow: create, choose a unit, ready, 3-second countdown, fight, results, "Again" keeps the room together.
- **Matchmaking for Public:** same boss and level, closest region, power within 25%. After 20 seconds, offer to fill empty seats with units borrowed from recent players, run by auto rules and labeled. A raid never fails to start for lack of people.
- Guests can be removed before the start, never after.
- Communication: 12 stickers and 6 quick phrases. No free chat at launch.

### 13.2 What makes co-op fun

- Each boss has at least two jobs that must happen at the same time, such as one player breaking while another protects.
- **Arts Chain:** Arts from different players within 3 seconds add 10% damage per link, up to 30% [OURS]. The screen counts it loudly.
- Everyone sees who is ready to cast.
- The result screen praises one thing each player did best.

### 13.3 Weekly Raid

- One boss from Monday 04:00 UTC to the next Monday. Five levels. Unlimited tries.
- Full rewards from the first 3 wins a week per player. After that, gold and materials only.
- Rewards: Ascension cores, unit Limit Break Stones, 7 crystals a week in total, a cosmetic frame for level 5.
- Bosses rotate. Launch has 2 raid bosses with 3 changeable rules each.

### 13.4 Disconnects

| Case | Result |
|---|---|
| Lost connection | Auto rules take over after 3 s. The player can return for the whole battle and still gets rewards |
| Player leaves on purpose | Auto takes over. No reward for that player |
| Host leaves | Nothing breaks. "Host" only means who paid and whose Luck counts most. Both are locked at the start |
| No input at all from a player | Full rewards 3 times a day, then half |
| Server restarts | Room closes, energy refunded, apology text |

### 13.5 Friends

100 friends. Add by code, or from the results screen. See online status and join an open room with one tap. A first battle with each new person gives 1 crystal, up to 100 in total [GS idea].

### 13.6 Guilds

30 members, a leader and 3 officers, invite or open. One screen: members, this week's raid progress, open guild rooms. **Weekly guild goal:** total raid wins with three reward steps for every member who took part. Guild shop. Names are filtered and can be reported. Text chat comes later, because it brings moderation duties.

**Done when:** 4 real phones on 4 networks finish a raid; one phone in airplane mode for 20 seconds returns to the fight; 95% of 1,000 bot rooms finish; a room fills or offers borrowed units within 20 seconds.

---

## 14. Screens and controls

### 14.1 Look

New and ours. Clean and modern menus around rich characters. The style guide is written in Phase 1 and approved by the founder before menu work starts. It sets colors, type sizes, spacing, buttons, frames for each rarity, icons, motion speeds, and the battle overlay.

- Battle is landscape. Menus are portrait and work with one thumb.
- Any two screens are at most 3 taps apart.
- A menu opens in under 300 ms. A battle loads in under 4 seconds.

### 14.2 Screens

Boot, title, age question, starter choice. Home. Story map, stage detail. Team builder. Battle, pause, results, continue. Unit box, unit detail with tabs (stats, growth, equipment, story). Level, evolve, awaken, ascend, limit break, boost. Equipment box, detail, enhance, craft. Banner list, banner detail, odds, reveal, summary. Giant Bosses, Weekly Raid, room list, room, room results. Arena home, opponents, defense team, shop. Event home, event shop. Friends, guild. Missions, mail, news, shop, purchase history. Settings, account link, delete account, support, licences. Offline, maintenance, update required.

Every screen needs five states designed: normal, loading, empty, error, and locked with the reason.

### 14.3 Battle overlay

- Bottom: four unit cards. Each shows health, gauge in 100-point segments, skill ring, three equipment buttons, status icons.
- Top: boss name, health with number of bars left, break bar, 5 orbs, status icons.
- A ready Arts card pulses. The swipe has a clear pull and release feel.
- Top right: auto, speed, pause.
- Big damage numbers. Critical, super critical, weak and resisted each look different, not by color alone.

### 14.4 Comfort settings

Text size, reduced flashes, reduced shake, color-blind safe element shapes, battery saver at 30 frames, separate volume for music, effects and voice.

**Done when:** every screen is captured by the screenshot test on a small phone, a large phone and a tablet in all five states, and nothing overlaps or cuts off.

---

## 15. Art and animation pipeline

### 15.1 The target

GS characters are not simple pixels and not smooth cartoons. They are detailed small figures with big heads and strong shapes, animated frame by frame with bright effects on top. Our target in one line:

> A collectible figurine painted in high-detail pixels, about 2.5 to 3 heads tall, dark colored outline, 3-step shading, readable at thumb size, exploding with light when it attacks.

It must feel as good as GS. It must not look like a GS character.

### 15.2 The key lesson, and an honest limit

GS separates the **body** from the **effects**. That also suits AI. Current guides agree that AI is good at short, simple motion and still weak at long, complex attack combos. So:

- The body does one clear action: wind up, strike, recover. Under 1 second.
- The spectacle comes from effects, camera, cut-in, hit pause, shake and sound. Those are built by code and are fully in our control.

**No source proves that today's tools can match GS for a whole roster without human artists.** Phase 1 exists to prove it on one character before anything depends on it.

### 15.3 Steps for one character

| Step | Work | Tool | Passes when |
|---|---|---|---|
| 1 Brief | Role, element, race, personality, shape, 5-color palette, weapon, 3 things nobody else has | Agent | Unlike every existing unit's outline |
| 2 Key art | 8 designs, pick 1, refine | Image model | Founder approves for 5★ and Ascended |
| 3 Battle still | Same character in battle style, side view, flat green background, whole body, nothing cropped | Image model with the style sheet and key art as references | Matches the master character's proportions and light |
| 4 Clean-up | Fix hands, weapon, eyes. Save the edit record | Image editing by agent or founder | No errors at 200% zoom |
| 5 Clips | One image-to-video clip for each action from the approved still. Camera locked. No effects in the clip | Video model | Passes the checks in 15.4 |
| 6 Cut out | Remove background, line up the feet, fix scale and color | Scripts | Feet drift under 2 px. No green edge |
| 7 Frames | Pick key frames, retime, mark the hit frame | Scripts plus agent review | Timing matches 15.6 |
| 8 Finish | Shared palette, outline, fixed noise so nothing shimmers | Scripts | Same look as the master side by side |
| 9 Pack | Atlas and `animation.json` | Scripts | Loads in ArtLab with no code change |
| 10 Effects | Built separately (15.5) | Agent | Readable in a crowded fight |
| 11 Review | Contact sheet and in-game clip | A reviewer agent that did not make it, then the founder | Score of 8 of 10 or better in every row of 15.4 |

**Start from Agent Sprite Forge** (MIT). It already does one approved still, one clip per action, automatic retakes, cut-out, loops, timing and atlas export. Copy one fixed version into `/tools/art`. Its public notes say several parts were not yet tested live, and it has no Unity export, so write our own Unity importer. It can use fal.ai, BytePlus, Google, OpenAI or xAI keys. Higgsfield works through its MCP or CLI, and needs a small adapter that drops finished clips into step 6.

**Never put GS images into a prompt or a reference slot** (law 7).

### 15.4 Quality checks

**By script:** same height within 2%, feet position, palette distance from the master, no extra limbs or objects, no camera move, first and last frame match for loops, clean edges.

**By a reviewer who sees only the output:** shape readable at 120 px, same face and costume in every frame, weight in the motion, clear wind-up, strong strike pose, no melting, fits beside the other units.

Three failed tries on one action: simplify the action. Still failing: use the fallback in 15.7.

### 15.5 Effects

- Layers for each Arts: charge, travel or slash, impact, after-glow, floor light, screen effect.
- Made with Unity particles, shaders and flipbooks. Flipbooks can come from video clips on black, drawn with additive blending.
- `effekseer-vfx-skill` (MIT) lets agents build and review effects, and supports Unity 6. It does not document phone support, so test it on a real phone before adopting it.
- Each element has its own shape language. Fire curls, Water arcs, Earth breaks, Light rays, Dark smears.
- Every strike has: 2 to 5 frames of hit pause, a flash, a shake sized to damage, a sound.
- At most 2 full-screen layers at once. Never flash more than 3 times a second.

### 15.6 Actions and timing, 24 frames per second

| Action | Frames | Loop | Hit frame |
|---|---|---|---|
| idle | 24 | Yes | |
| move | 16 | Yes | |
| basic_1, basic_2, basic_3 | 12 each | | 5 |
| skill | 20 | | 9 |
| arts | 30 | | 14 |
| true_arts | 36 | | 18 |
| super_arts, Ascended only | 36 | | 18 |
| hit | 6 | | |
| guard | 8 | | |
| victory | 24 | Last 12 | |
| ko | 16 | | |

216 frames, or 252 for Ascended. Frame size is 384 x 384, with the figure about 260 px tall. Bosses use 768 x 768 at 12 to 15 frames per second and may be split into 2 or 3 parts.

**Memory:** about 14 MB per unit in ASTC 6x6 before trimming. Budget for one battle: 200 MB of textures.

**Stills per unit:** key art, portrait, icon, Arts cut-in, True Arts cut-in, Super Arts cut-in for Ascended. Cut-ins move through code: layers, zoom, streaks, shake.

```json
{
  "unit": "u_fire_attacker_01",
  "fps": 24,
  "pivot": [192, 344],
  "actions": {
    "skill": {
      "frames": 20,
      "loop": false,
      "hits": [9],
      "effects": [{ "frame": 7, "id": "fx_fire_slash_m", "at": "weapon" }]
    }
  }
}
```

### 15.7 The art gate and the fallbacks

One Ascended attacker, one supporter and one boss are made completely, put in a real fight, and judged on a phone.

**It passes if** the founder says yes; at least 7 of 10 GS or gacha players, asked without being told how it was made, rate it "as good as or better than the games I play"; and a second unit can be made with half the manual fixes of the first.

| If it fails | Do this |
|---|---|
| A. Only attacks look weak | Shorten body motion further and move more into effects |
| B. The character changes between clips | Make a 3D model with AI, rig it, animate it, and render it to frames in our style. Very steady, less painted |
| C. Idles and loops wobble | Split the still into layers and move them on bones for idle and move only. Spine data needs a Spine licence |
| D. All of the above fail | Pay an artist for the master unit and for clean-up only. Bring the founder one priced option |

**Cost guide, an estimate and not a quote:** 12 to 13 clips, 3 tries each, at the Higgsfield prices one guide lists (about 30 credits per short clip, about $1 for 16 credits) is roughly $70 a unit before stills. Log the true cost of the first unit and use that.

### 15.8 Ownership and honesty

- In the US, purely AI-generated images get no copyright protection. Anyone could copy them. Human choices and edits can be protected. So keep records: designs rejected, edits made, who chose what. The repo holds one `asset.json` per asset.
- Register the final game name and main character names as trademarks before launch. A lawyer does this.
- Use paid plans whose terms allow commercial games. Save a copy of the terms on the day of use.
- Some gacha players dislike AI art, and careless AI art has hurt trust in this genre. The answer is quality and honesty: never deny it, and fix every visible error before release.

### 15.9 Working names

Code and config use plain ids that players never see: `ether`, `arts`, `true_arts`, `boost_atk`. Display names live only in `/strings/names.en.json`. While we build, that file uses the GS terms. In Phase 9 one ticket replaces the file. A test then fails the build if any word on the banned list appears in text, images or audio that a player or store reviewer can see or hear, including the store page.

**Banned list:** Grand Summoners, Battle Ether, True Arts, Super Arts, Awoken, Awakening Soul, Dream Awakening, Summoners' Road, Rainbow Gem, Soulgem, Tasmon, Kilmon, Tufmon, Defmon, Golcat, Metal Chicken, Crest Palace, Lucky Apple, True Weapon, Alchemy Stone, Secret Weapon.

Plain genre words such as skill, arena, raid, luck, limit break, evolve and energy stay.

---

## 16. Audio

- **Music, 12 tracks:** title, home, story calm, story tense, 3 battle, giant boss, weekly raid, summon, victory, defeat. Loops cleanly. Boss music has a second layer that enters below 50% health.
- **Effects:** about 180. Each element has its own hit family. Interface sounds are short and soft.
- **Voice:** 8 short lines per 5★ and Ascended unit: summon, skill, Arts, True Arts, hurt, win, fall, home. Use only licensed synthetic voices, never a copy of a real person.
- **Terms seen in November 2026, check again on the day:** Eleven Music allows indie games under $500,000 revenue. ElevenLabs sound effects need a paid plan. Suno needs a paid plan at the time the song is made. Udio does not allow it.
- Mix so that Arts and warnings are always heard.

---

## 17. Data and server API

### 17.1 Config files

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

### 17.2 Database

`players`, `logins`, `units`, `equipment`, `items`, `teams`, `wallet`, `wallet_ledger`, `pulls`, `pity`, `battles`, `stage_progress`, `missions`, `mail`, `friends`, `guilds`, `guild_members`, `arena`, `raid_week`, `purchases`, `requests`, `config_versions`, `admin_log`.

- `wallet_ledger` and `pulls` can only be added to, never edited.
- A balance always equals the sum of its ledger. A nightly job proves it.
- `requests` keeps each request id and its answer for 7 days.

### 17.3 Calls

| Area | Calls |
|---|---|
| Account | `Login`, `LinkAccount`, `SetAgeBand`, `ExportData`, `DeleteAccount` |
| Player | `GetState`, `GetConfigVersion` |
| Battle | `StartBattle` returns seed and token, `FinishBattle` takes inputs and returns rewards, `ContinueBattle` |
| Units | `LevelUp`, `Evolve`, `Awaken`, `Ascend`, `LimitBreak`, `Boost`, `Lock` |
| Equipment | `Equip`, `Enhance`, `LimitBreakItem`, `Craft` |
| Summon | `GetBanners`, `Pull`, `ClaimChoice` |
| Shop | `BuyWithCurrency`, `VerifyPurchase` |
| Social | `Friends*`, `Guild*`, `Report` |
| Arena | `ListOpponents`, `StartArena`, `FinishArena`, `SetDefense` |
| Misc | `ClaimMission`, `ClaimMail`, `EventShopBuy` |
| Live room | `Create`, `Join`, `Leave`, `SetUnit`, `Ready`, `Start`, `Input`, `Resync`, `Sticker` |

Every changing call takes `requestId`, runs in one database transaction, and returns the new state of what it changed.

### 17.4 Admin page

A private web page for the founder: find a player, see their ledger, send mail and gifts, turn flags on and off, schedule banners and events, start maintenance, view key numbers. Every action is logged.

---

## 18. Money, accounts and age rules

### 18.1 Why this part is not relaxed

It is a game, but it takes real money. Two things go wrong in practice: someone finds a way to give themselves free crystals, which kills the economy, or a player pays and gets nothing, which gets the app reported and refunded. Eight tests cover it.

### 18.2 The eight tests

1. The same purchase sent twice gives crystals once.
2. A fake or altered purchase gives nothing.
3. A refund removes the crystals. The balance may go below zero, and then spending stops until it is repaid. Units are never deleted.
4. Two phones pulling at the same moment cannot spend the same crystals.
5. Changing the phone's clock changes nothing.
6. An edited battle result is refused.
7. One player can never read or change another player's data.
8. No keys or passwords in the repo or the app. A scan runs on every check.

### 18.3 Accounts

Guest by default. Link with Apple or Google to save progress. If the account to link already has progress, show both and let the player choose. Never merge or overwrite silently. Account deletion is inside the app, as Apple requires.

### 18.4 Age and region rules

This is a build list, not legal advice. Have a games lawyer review it once before launch.

| Rule | What we build |
|---|---|
| Apple requires odds to be shown before purchase | Odds on every banner |
| Brazil bars paid random items for under 18s since March 2026 | Not sold in Brazil at launch |
| Belgium and the Netherlands are reported to treat them as gambling | Not sold there at launch |
| Europe rates new games with them 16 or higher since June 2026 | Rate and advertise for 16+ |
| The US case against Genshin's publisher: parent consent under 16, truthful odds, and pulls buyable directly with dollars | Paid pulls blocked under 16 everywhere. Direct buy exists (11.4) |
| US states and others have app store age laws starting at different dates | Use Apple's Declared Age Range and Google's age signals where offered. Region behavior lives in `regions` config |

- Ask for a birth month and year with no hint about what is allowed. Store only the age band.
- Under 13: guest play only, no linked account, no social features, no purchases at launch.
- Optional monthly spending limit in settings, for everyone.
- `regions` can switch off paid random items per country without an app update.

---

## 19. Testing and quality

### 19.1 The one command

`scripts/check.sh` runs, in order: formatting, secret scan, config validator, `Game.Sim` tests, server tests on a real temporary Postgres, client build check, client tests, banned words test (from Phase 9). Fast mode finishes in under 5 minutes. Full mode adds device builds and runs before each merge to a phase branch.

### 19.2 Bots

- **Balance bot:** plays every stage with three team types and reports time and win rate.
- **Player bot:** goes through the first 7 days using only server calls.
- **Room bots:** 1,000 co-op rooms with random delay, loss and quitting.
- **Banner bot:** 1,000,000 pulls.

### 19.3 Budgets

| Thing | Limit |
|---|---|
| Oldest supported | iOS 16, iPhone 11. Android 10, 4 GB memory |
| Frame rate | 60 on iPhone 12 and mid-range Android. 30 minimum on the oldest |
| Memory in battle | 900 MB |
| First download | 250 MB. Other art streams later |
| Cold start to Home | 8 seconds |
| Crash-free sessions | 99.5% |
| Battery | Under 15% per hour on iPhone 12 |

### 19.4 Numbers we collect

First session steps, stage results, team choices, room fill time, room finish rate, disconnects, pulls, purchases, crash reports, day 1, 7 and 30 return. No personal data. No tracking across other apps.

---

## 20. Build phases, zero to App Store

A phase ends when a person checks its finish line on a real phone. Do not start work that depends on an unfinished gate.

### Phase 0: Foundation
Repo, checks, four scenes, config loader and validator, `Game.Sim` skeleton, server with login, a build on the founder's phone.
**Agent test:** two agents add two features at the same time with no conflict.
**Finish line:** the app opens on the founder's phone, logs in, and shows a value from the server.

### Phase 1: The fight and the art gate
Two lanes at once.
- **Fight:** all of section 6 with placeholder shapes. 4 units, 1 boss, 3 waves.
- **Art:** style guide, master character, then the gate in 15.7.

**Finish line:** the founder plays the boss fight on his phone with real art and wants to play it again. At least 5 of 8 people who are not friends or family ask for another try. The same battle gives the same result on iPhone, Android and server.

### Phase 2: The raid
Live rooms, reconnect, auto takeover, borrowed units, stickers.
**Finish line:** section 13's "Done when" list passes with 4 real phones.

### Phase 3: Collection
Accounts, unit box, growth ladder, equipment, team builder, server-checked rewards.
**Finish line:** a player takes one unit from level 1 to Ascended through real screens.

### Phase 4: Summon and economy
Banners, pity, reveal, energy, missions, mail, Luck, shop with currency, economy simulator.
**Finish line:** the banner and economy tests pass. The founder plays 3 days on a fresh account and never wonders what to do next.

### Phase 5: World
Story, daily stages, Giant Bosses, first session, unlocks.
**Finish line:** 5 new people play the first session with no help. All 5 finish it.

### Phase 6: Endgame
Weekly Raid, friends, guilds, Arena, both event templates.
**Finish line:** a guild of 8 testers completes a week.

### Phase 7: Money and rules
Purchases, refunds, age and region rules, account link and deletion, admin page.
**Finish line:** the eight tests pass, and a real sandbox purchase and refund work on both platforms.

### Phase 8: Full art and sound
Starts in small steps as soon as the art gate passes and runs beside Phases 3 to 7. Everything in section 21.
**Finish line:** no placeholder left. One more new unit goes from brief to playable in under 14 days of normal running.

### Phase 9: Polish and rename
Every screen, sound, speed and memory limit. The new names. Any numbers the founder wants different from GS. Privacy policy and terms.
**Finish line:** banned words test passes, budgets in 19.3 pass, and the founder signs off every screen.

**Nothing leaves the team before Phase 9 is done.** Builds for the founder and named testers under an agreement are fine. Public tests and store pages are not.

### Phase 10: Beta
TestFlight and Google closed testing. Personal Google Play accounts created after 13 November 2023 need 12 testers for 14 days in a row.
**Finish line:** 100 or more testers, 7 days, crash-free at or above 99.5%, no open bug that loses progress or money.

### Phase 11: Test-market launch
Release in Canada and one lower-cost country where paid random items are allowed.
**Go worldwide when:** day 1 return is 35% or more, day 7 is 12% or more, 85% of matched raids finish, and 1.5% of players pay by day 30. If not, fix the weakest number first. Do not buy ads yet.

### Phase 12: App Store and Google Play release
Store page, screenshots from the real game, age forms, privacy answers, review notes with a test account, support address, plan for the first 6 weeks of banners and events, on-call plan.
Uploads from April 2027 need the iOS 27 SDK. Check both stores' current rules on the day.
**Finish line:** approved, live, and a stranger can download it, play it, pay for something, and get what they paid for.

---

## 21. Launch content list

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

---

## 22. Founder's checklist

### 22.1 Check in the real game, about 20 minutes

Answers go into config. No code waits on them.

1. Can a unit's attack miss because the enemy stands higher or lower on the field?
2. Do Broken bosses drop yellow orbs?
3. How many seconds does a boss stay Broken?
4. With 80 to 99 Luck, do you always get one Luck drop?
5. Does "critical damage up 50%" turn 1.25 into 1.75?
6. Open the community "Damage Formula Guide" on the GS Companion guides page. Do its killer rules match 6.5?

### 22.2 Only you can do these

| Needed by | Item |
|---|---|
| Phase 0 | Apple Developer account, Unity account and licence check, GitHub repo, AWS account with a spending alert, a Mac or a cloud Mac build service |
| Phase 1 | Keys and budget caps for the image and video tools. Approve the style guide and the master character |
| Phase 3 | Google Play account. A company account is cleaner than a personal one |
| Phase 7 | Company, bank and tax forms in both stores |
| Phase 9 | Final game name and term names. One lawyer review: names, age rules, terms, privacy, patents |
| Phase 12 | Press release on the button |

---

## 23. Edge cases

Each one becomes a test in the ticket that builds the system.

**Summon.** Connection drops after paying: the retry returns the same units. Banner ends between tap and arrival: refused, nothing charged. Crystals run out on another phone: refused, balance refreshed. Box full: mailbox. Rates changed while the screen was open: refused, screen reloads.

**Battle.** App killed mid-battle: offer to resume from the saved inputs within 10 minutes, or give up and refund the energy. Phone call: pause. Everyone dies on the same tick as the boss: the player wins. Two breaks in one tick: count one. Revive at the moment of wave change: allowed. Healing above maximum: ignored. Battle longer than 10 minutes: ends as a loss.

**Co-op.** Two players take the last seat: one gets it, one sees the list again. Same account on two phones: the newest wins and the old one closes. Different app versions: cannot join, with a clear update message. A player's unit is changed elsewhere during the fight: the fight uses the saved copy.

**Growth.** Fusing a locked, equipped or team unit: blocked with the reason. Level overflow: extra XP is returned as XP items. Double tap: one upgrade.

**Time.** All days start at 04:00 UTC on the server. Daylight saving changes nothing. Event ends during a battle: rewards still count if it started in time.

**Money.** Purchase finishes while the app is closed: granted at next start. Store is down: clear message, no crystals promised. Player deletes the account with crystals left: warn, then delete.

**Social.** Blocked player joins by code: refused. Guild leader gone for 30 days: the most active officer becomes leader. Rude name: filtered, reportable, resettable by admin.

**Config.** Bad config upload: validator refuses it and the last good version stays. A unit is removed from banners: owned copies always keep working.

---

## 24. Sources and evidence

**Grand Summoners systems.** Fan sources, not official. Two or more agree on elements, crit, Luck from 100 up, co-op split and energy.

| Topic | Source |
|---|---|
| Damage formula, crit, super crit, element, break | https://altema.jp/grandsummoners/damage |
| Gauge categories | https://altema.jp/grandsummoners/gauge |
| Luck and co-op Luck | https://altema.jp/grandsummoners/luck |
| Status effects, energy, terms | https://altema.jp/grandsummoners/yougokaisetu |
| Battle basics, equipment types, co-op | https://altema.jp/grandsummoners/gamesystem |
| Equipment growth and rates | https://altema.jp/grandsummoners/soubikyouka |
| Early game flow | https://altema.jp/grandsummoners/joban |
| Rates, prices and pity | https://altema.jp/grandsummoners/gachaenshutsu |
| Super awakening | https://altema.jp/grandsummoners/choukakusei |
| Large raids | https://altema.jp/grandsummoners/raidbattle |
| Arena | https://esegamer.com/22709 |
| Growth values | https://esegamer.com/22637 |
| Orbs, no gauge over time | https://esegamer.com/22424 |
| Units move by themselves, 3 waves, auto default | https://tvtropes.org/pmwiki/pmwiki.php/VideoGame/GrandSummoners |
| Gauge per second, auto rules, monthly crystals | https://docs.google.com/document/d/1pJ8ukpS6i5-q74Tr_L3Rb0mQgZp0rmDFL0r7rhQxPqA/mobilebasic |
| Ether rate, limits, blind | https://gachazone.com/grand-summoners-guide/ |
| Boss health | https://gachazone.com/grand-summoners-giant-boss-guide/ |
| Unit data, release pace, boss DEF | https://gscompanion.com/ |

**How GS is made.** Studio talk: https://gamebiz.jp/news/234206. Interview: https://gamebiz.jp/news/158243. Programmer jobs: https://nextninja.net/recruit/recruitprogram/ and https://www.green-japan.com/job/114237. Older post listing cocos2d-x: https://jobs.forkwell.com/nextninja/jobs/8358

**Stack.** Unity support: https://unity.com/releases/unity-6/support. Unity 6.7: https://makaka.org/unity-tutorials/best-version. MagicOnion: https://github.com/Cysharp/MagicOnion. Cysharp libraries: https://github.com/orgs/Cysharp/repositories. .NET support: https://dotnet.microsoft.com/platform/support/policy/dotnet-core. Nakama languages: https://www.metaplay.io/comparisons/metaplay-vs-nakama (a competitor's page). Hiro: https://heroiclabs.com/hiro/. Agents on Unity: https://github.com/m4bwav/unity-agent and https://github.com/siiplasplas/unity-parallel-agents

**Art.** Agent Sprite Forge: https://github.com/0x0funky/agent-sprite-forge. Effects skill: https://github.com/kanaworksai-hue/effekseer-vfx-skill. Limits of AI animation: https://ai-game.dev/blog/ai-sprite-pixel-art-generator. Layer rigging: https://rig-c.org/. Higgsfield: https://techsy.io/en/blog/higgsfield-mcp-claude-code. Spine price: https://digiclawstudio.com/blog/spine-essential-vs-pro/. Ownership: https://blog.promise.legal/ai-game-assets-what-studios-own-2026/. Player trust: https://www.dexerto.com/gaming/popular-gacha-game-dev-blames-ai-slop-for-damaging-player-trust-3302968/. Audio terms: https://ai-game.dev/blog/ai-music-sound-effects-for-games

**Rules.** Loot box laws: https://www.futura.law/media-center/articles/loot-boxes-regulation-2026. FTC: https://ftc.gov/business-guidance/blog/2025/01/level-tips-businesses-ftcs-settlement-genshin-impact-developer-hoyoverse. Apple summary: https://github.com/mjmirza/app-store-compliance/blob/main/docs/APPLE.md. App store age laws: https://devoria.fr/en/blog/app-store-age-verification-texas-utah-brazil. Google testers: https://support.google.com/googleplay/android-developer/answer/14151465

**Conflicts we resolved**

| Topic | Disagreement | Choice |
|---|---|---|
| Broken bonus | 1.25 or 1.3 | 1.25, from the source with worked math |
| Luck 80 to 99 | Guaranteed drop, or percent chance | Percent chance. Checklist item 4 |
| Limit Break items | 5 at a time, or 10 in total | 10 in total. Two sources |
| Latest Unity LTS | 6.3 on Unity's page, 6.7 on a blog | Start on 6.3 |

**Not proven by any source:** that AI tools can match GS art across a full roster (Phase 1 tests it), the exact GS engine, and all [OURS] numbers until the bots and players test them.
