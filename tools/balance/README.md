# The balance tool

    dotnet run -c Release --project tools/balance/Game.Balance              plays every stage, says what is out of balance
    dotnet run -c Release --project tools/balance/Game.Balance -- config --write    first fills in health, attack and power of the enemies

    dotnet run -c Release --project tools/balance/Game.Balance -- --heroes     every hero against the ruler, 5 to 9 minutes for ten on four cores
    dotnet run -c Release --project tools/balance/Game.Balance -- --rows       measures the damage a second of combat.difficulty from level 60 on

More: `--fights 200` for a quick look (1,000 without it), `--only raid_dawn` for the stages whose id begins like that, `--settings` for the table of new units below, `--uses` for what becomes of each ability. It is also a step of `scripts/check.sh`. The same config gives the same table on
every machine: the seeds are 1, 2, 3 and so on, and nothing in it reads a clock.

## Where the numbers of an enemy come from

Nobody types them. `combat.difficulty` holds the two tables of section 6.10 of the spec.

- **Health** = seconds to kill x damage per second of the reference party at that `level`, divided by how many of the kind are in a wave.
- **Attack** = the attack of a unit at that level.
- **`powerBp`** of a skill: the damage formula turned around, so that one hit takes `healthShareBp` of the health of the average unit.
- Defense is 1,000, as section 6.10 says for late bosses.

So when a fight is too long or too short, **change the kits, never the health**.

## Who plays

The reference party stands in `party.json`: four units with three items each. At level 90 it has the stats of `units.json` and `equipment.json`,
below that 15% at level 1 and an equal step up with each level, the curve of the table. Below level 70 it is not awakened: 100 gauge,
Arts only, two passives. From 70 on it is, with True Arts, Super Arts and 300 gauge: no hero can awaken earlier, and a free daily player does it on day 3 (T-147). That it wears three 5-star items at level 70 is a little more than a normal player has.

| Line | Who |
|---|---|
| auto, as a new unit comes | A normal player who never opened the auto settings |
| plays well | By hand, looking three times a second: heals and protects when it is needed, stuns to stop the big attack, breaks. Awakened, it saves gauge for the button of `combat.auto.newUnitArts`, so it differs from auto in the hand and not in the button |
| 10 levels lower | The first one with a weaker party. It may win at most `limits.lowerWinBp`, or the stage is too easy |
| everything On * | Auto with every slot On. Only to look at |
| saves for Super Arts * | From level 70 on. The best button in nearly every fight, and too quick for the limits: see below. A fourth of the fights |
| not awakened yet * | The same level 70, with the team that still needs the giant's fragments to awaken |

Nobody has such items in the first levels. `newTeams` in `party.json` play there: at level 1 with nothing on, up to level 15 with one worn item each.

## Every hero against the ruler (`--heroes`)

`ruler.json` holds four heroes with their items and eight fights, copied on 28 December 2026. Each hero of the config takes the place of the one of his role (tank: Oriel's, debuffer: Kaeda's)
and the tool compares the time. 100 is as quick as the four, more is quicker. **Pace counts won fights only, so read it with the wins beside it**: 120 with 4% wins is a hero who loses.

- **What is frozen:** the kits, stats and items of the four, all 5-star items, the enemies. Their rows go into the live config under ids of their own (`ref_`), so both play in one real
  fight. **What is not:** the rules of a fight in `combat.json`, `bosses.json` and `status.json`. A rule holds for everybody, and moves both sides.
- **Which button:** `Plan`. Every button, every pair in turn, and every pair with one kept up while its effect lasts; for the best two also "only at need", "only while Broken" and "state first".
  8 fights each, 32 for the best three. Then the other three heroes look for a better button beside him. What counts there is the time played **for each win**.
  The numbers come from 200 **other** fights: the quickest of many in a few fights is partly the luckiest.
- **Fair:** the hero he replaces is searched for in the same way. So who is what the copy is has exactly 100 in all eight.
- **Items:** what the reference hero wears where it fits, else the first of the copy. New items come in with a new copy only.
- Burns, poison and items that come round faster are in the time by themselves, and have a column so that one sees where it comes from. A burn of today is about 1.5% of what a team does.

**"±" is large.** 200 fights leave 3 to 5 points in fights with a boss. Before a hero is refused for two points, play `--heroes --only u06 --fights 2000`.

| Fight | Time | What is different | The four win |
|---|---|---|---|
| usual boss | 90 s | blows of 10% and 60% of health, break bar 32,000, 60% less damage for 11 of 14 s like all bosses of today | 100% |
| short, long | 30, 180 s | only its health | 100% |
| waves | 60 s | five times three small ones | 100% |
| no break bar | 90 s | | 100% |
| only while Broken | 150 s | bar 10,000, blows of 7% and 45% | 100% |
| hard hits | 90 s | 13% and 80% | 92% |
| wall | 90 s | 19% and 105% | 63% |

28 December 2026, 200 fights for each number, seeds 100,001 to 100,200:

| | usual | short | long | waves | no bar | only Broken | hard hits | wall |
|---|---|---|---|---|---|---|---|---|
| u01, u02, u04, u05 | 100 | 100 | 100 | 100 | 100 | 100 | 100 | 100 |
| u06 for Maren | 78 ±3 | 97 ±5 | 79 ±3 (79% won) | 97 ±1 | 87 ±3 | 89 ±1 | 86 ±5 (48%) | 120 ±16 (4%) |

**A new copy** (`--freeze 2027-01-31`, two minutes) takes the kits of the day and finds the health of the enemies again. It is meant **once more**: after T-134, when the ten are what they are on launch day. Then
`--rows`, `--write`, and the sum in `HeroTests.RulerIsFrozen`. With `launchedAt` in `power.json` the tool refuses it.

## The damage of level 60 to 90 (`--rows`)

The table of the spec is from before heroes had Super Arts. So these rows are measured: the four, at that level and awakened from 70 on, against the usual boss of the ruler with so much health that
he lasts 90 s. 1,000 fights for each number, seeds from 100,001, 95 of 100 times off by at most 1.2%.

| Level | Spec | **Written** | By hand, True Arts | On auto | By hand, Super Arts |
|---|---|---|---|---|---|
| 60 | 7,570 | **8,000** | 8,000 | 6,880 | not awakened |
| 65 | 8,460 | **8,280** | 8,283 | 7,140 | not awakened |
| 70 | 9,360 | **16,000** | 16,007 | 14,344 | 24,450 |
| 80 | 11,200 | **17,000** | 16,980 | 15,219 | 25,899 |
| 90 | 13,700 | **17,900** | 17,872 | 16,000 | 27,219 |

That the way of measuring is right shows at 60 and 65: there it gives the numbers of the spec within 6%. Without the hard shell of a boss the four do 40,000 at 90.

**What does not fit, and no row can cure:**

- **The best button is too good.** Whoever saves for Super Arts does half as much again as who uses True Arts, and ends the giant in 49 s of 83 and the raids in 116 and 128 s of 180. A row that
  fits him is too much for auto play: 20,000 made the giant 112 s on auto. The kits of T-134 have to bring the two nearer.
- **The giant is two fights in one.** With the health for an awakened team, one that is not awakened yet needs 138 s by hand and wins 84% (auto 181 s, 49%), and free daily players who come for the first time win 34%
  (tools/economy). They come for what awakens their heroes. It needs an easier giant of its own.
- `known-problems.json` has what the tool itself finds and nobody can repair yet: the last boss of Hard chapter 3 falls in 6 s. The tool prints it, and turns red when more comes up or when one is gone.

## The story and the daily stages

They have wider limits, and the tool plays each fight only once (20 times, on auto and by hand), also when several stages are the same fight.

- **Wins:** the same as for a Giant Boss, 70% on auto and 95% by hand. That a team ten levels lower wins is no problem.
- **Time:** from a third of the target to two and a half times as much. `contentBp` is one number for a level, and its stages have one, two or three
  waves, so no number meets all of them. Who plays well ends a wave with one Arts. Gauge and the share of one hit: no limit for the gauge, the same for a hit.
- `contentBp` weakens both sides. The power of an enemy is worked out against it, so a hit still takes its share. **An enemy row stands only in stages with
  one `contentBp`**, or the tool says so.

These limits were chosen after the first numbers were there: with the 20% of the Giant Boss every one of the 50 fights would need kits of its own.
`StoryBalanceTests` also holds that every starter with any three of the free draw wins 1-1, 1-2 and 1-3 with nothing on. Whoever drew fewer
kinds and has only three different units often loses 1-3 at level 1 on auto. That is no dead end: 1-1 and 1-2 are won always and can be
played again, six wins of them bring all three to level 5, and there every such team wins 1-3 at least 7 times in 10, most of them always (`ThreeUnitsWinAfterALevelUp`).

## When it says no

The fights are drawn by chance, so the average is never quite the truth. **"Surely between"** is the interval of Wilson: with 95% certainty
the real share of wins lies in it. A limit of wins or of time is broken only when the whole interval is on the wrong side, so other seeds
do not turn a good game red. A level of the Weekly Raid gets a fourth of the fights (`Report.RaidShare`), or the check would take ten minutes: when its
numbers change, play `--only raid_ --fights 4000` once. A stage without a `level` is a problem too, and so is a config in which no fight was played.

`BalanceTests` plays only 200 fights and is therefore more careful: 4.5 standard deviations to each side instead of 1.96. For a game that lies
exactly on a limit the chance of a wrong no is 0.8 in 10,000 for the three limits of wins together (`ATestIsNotAGameOfDice` adds up
the binomial numbers). All its other limits are at least 13 standard deviations away.

## What a new unit does on auto (ruling R48)

The first of the four that wins at least 70% of 1,000 fights at the level of the stage is the one in `combat.auto.newUnitSlots`: **c**.
Players change it for each unit as before. 2026-12-28, with an awakened team at level 70 (T-147), `--settings`:

    stage and setting of a new unit                                      wins  real time  lost in wave 1  in wave 2  in wave 3
    ------------------------------------------------------------------  -----  ---------  --------------  ---------  ---------
    fire_giant_advanced, a: everything for the boss only                   0%          -            1000          0          0
    fire_giant_advanced, b: skill On, the rest for the boss only         8.5%      174 s               0        719        196
    fire_giant_advanced, c: skill and items On, Arts for the boss only  96.6%       86 s               0          0         34
    fire_giant_advanced, d: everything On                               97.8%       66 s               0          0         22

In a and b the items wait for the boss, and with them all the healing. After a change of the fight, look at this table again;
`ANewUnitHasTheFirstSettingThatWins` holds the choice.

## Abilities that last longer (ruling R92, T-156)

Skills last 45 ticks instead of 25, Arts 80 instead of 38, and strike up to 12 times. Before and after, 27 December 2026, 1,000 fights (raid 250, with
4,000 the same picture):

| Fight, who | Time before, s | After | Wins before | After |
|---|---|---|---|---|
| Fire Giant, auto | 98 | 98 | 90% | 86% |
| Fire Giant, plays well | 85 | 84 | 95% | 95% |
| Dawn Herald 5, auto | 209 | 215 | 82% | 88% |
| Dawn Herald 5, plays well | 193 | 205 | 95% | 95% |
| Hollow Mountain 5, auto | 193 | 195 | 73% | 85% |
| Hollow Mountain 5, plays well | 186 | 194 | 100% | 98% |
| First daily stages of gold and XP, auto (1,000 fights) | 35 and 36 | 38 and 36 | 100% | 100% |

| Fire Giant, plays well | Uses of Skill before | After | Of Arts before | After | Share of the damage before | After |
|---|---|---|---|---|---|---|
| u01, attacker | 7.8 | 7.3 | 7.6 | 7.2 | 52.6% | 51.7% |
| u02, supporter | 7.7 | 7.3 | 7.7 | 7.4 | 13.1% | 13.4% |
| u04, breaker | 7.3 | 7.0 | 7.9 | 7.5 | 27.4% | 27.7% |
| u05, healer | 2.7 | 2.6 | 5.3 | 5.2 | 6.9% | 7.3% |

**A hero who falls before the last blow brings nothing.** That happens in 0.15% (by hand) and 0.37% (auto) of the uses in the fight with the giant, 0.07% and
0.09% before; in the raids 0.04% and 0.12%. The most is 5.7%: the Arts of u01 on auto in 1-10. No hero was stunned in the middle of an ability.

What had to give way, one thing at a time, each the smallest step that keeps the limits:

- `contentBp` of level 15: 2,750 to 2,800. The longer Skill of u01 alone cost the first daily stages 3 of 4 s; they took 40 s, and 40 s is the most.
- `orbMs` of the Dawn Herald: 6.4 to 6.5 s. By hand 87% of the fights were left of 95%: 0.9 big attacks in a fight came through instead of 0.4. No single
  length was the cause (all Arts as before: 92%, all Skills: 90%), and neither longer cooldowns of its other skills nor a higher `contentBp` helped.
- `wr_bright_plate_glow`, its magic: 5% to 2.5%. **The tool had counted wrong**: whoever falls loses his protection in the same tick, so a blow that killed through
  a protection stood in the table as an open one, 30% too small. Counted right, its big attack took 88% also before T-156, and 87% is the most.

## Words in the table

- **Target time**: the seconds of section 6.10, one wave after the other. **Real time**: the average of the fights that were won.
- **Gauge a second**: what one living unit gains. The goals of section 6.4 are for **generators** alone (ruling R49); orbs and gifts stand
  beside them. Which goal holds at which level: `combat.difficulty.points.gauge`. Orbs that fall on a full gauge count too.
- **One hit takes**: only hits on units without protection, from an enemy without "attack down". Each unit counts the same.
- **Work**: the dearest tick of all fights, in numbers of the hasher, the unit of `ReplayCostTests`. Counted, not measured: `Work.cs`.

## The three waves

Arts are kept for the boss, so waves 1 and 2 have to fall to skills and items alone, and the boss gets everything at once. So that it still
takes about a minute, the giant hardens its crust: 60% less damage for 11 of every 14 seconds. That is a skill of its own
(`en_fire_giant_crust`), not more health.

## What it does not know

Two ideas of section 21 need an effect with a condition, and the sim has none: Kaeda gets stronger the longer the boss is Broken (she has a
bonus that grows with each skill instead), and Rusk's break value doubles at 4 orbs (he has the highest break value instead).
