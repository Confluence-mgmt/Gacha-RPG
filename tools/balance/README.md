# The balance tool

    dotnet run -c Release --project tools/balance/Game.Balance              plays every stage, says what is out of balance
    dotnet run -c Release --project tools/balance/Game.Balance -- config --write    first fills in health, attack and power of the enemies

    dotnet run -c Release --project tools/balance/Game.Balance -- --heroes     every hero against the ruler, 5 to 9 minutes for ten on four cores
    dotnet run -c Release --project tools/balance/Game.Balance -- --rows       measures the damage a second of combat.difficulty from level 50 on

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
| plays well | By hand, looking three times a second: heals and protects when it is needed, stuns to stop the big attack, breaks. Awakened, it uses the button of `combat.auto.newUnitArts`, so it differs from auto in the hand and not in the button |
| 10 levels lower | The first one with a weaker party. It may win at most `limits.lowerWinBp`, or the stage is too easy |
| everything On * | Auto with every slot On. Only to look at |
| saves for Super Arts * | From level 70 on. The best button in nearly every fight, and too quick for the limits: see below. A fourth of the fights |
| not awakened yet * | The same level 70, with the team that still needs the giant's fragments to awaken |

**"Plays well" before awakening** uses Arts that also protect or stun as the attacks that they are, and heals under 80% of health. He still wins a little less than auto there, because he looks three times a second and auto looks in every tick.

Nobody has such items in the first levels. `newTeams` in `party.json` play there: at level 1 with nothing on, up to level 15 with one worn item each.

## Every hero against the ruler (`--heroes`)

`ruler.json` holds four heroes with their items and eight fights, copied on 28 December 2026 after the kits of T-134 were ready. Each hero of the config takes the place of the one of his role (tank: Oriel's, debuffer: Kaeda's)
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
| only while Broken | 150 s | bar 10,000, blows of 7% and 45% | 95% |
| hard hits | 90 s | 13% and 80% | 100% |
| wall | 90 s | 19% and 105% | 90% |

28 December 2026, 200 fights for each number, seeds 100,001 to 100,200:

| | usual | short | long | waves | no bar | only Broken | hard hits | wall |
|---|---|---|---|---|---|---|---|---|
| the four themselves | 100 | 100 | 100 | 100 | 100 | 100 (95%) | 100 | 100 (90%) |
| Veska for Kaeda | 92 | 116 | 84 | 93 | 85 | 103 | 96 | 103 (88%) |
| Tamsin for Maren | 93 | 97 | 83 (90%) | 94 | 88 (78%) | 100 (88%) | 82 (92%) | 94 (41%) |
| Dorrin for Oriel | 95 | 114 | 91 | 111 | 102 | 84 (15%) | 88 | 103 (88%) |
| Pell for Kaeda | 92 | 100 | 86 | 86 | 89 | 108 | 93 (94%) | 104 |
| Garrick for Kaeda | 89 | 97 | 87 | 87 | 91 | 111 | 91 | 102 |
| Halden for Maren | 90 | 98 | 85 | 90 | 88 | 104 | 89 | 88 (78%) |
| Sable for Maren | 95 | 96 | 92 | 116 | 86 | 83 (86%) | 85 | 92 (76%) |

In brackets the share of fights won, where it is under 95%. "±" is 1 in the waves, 2 to 4 in most fights, 6 while only the Broken boss is hurt and at the wall.

**A new copy** (`--freeze 2027-01-31`, two minutes) takes the kits of the day and finds the health of the enemies again. **It was done after T-134 and is not meant again**: the ten are what they are on launch day. One copy
is not enough: the health of the enemies follows the plans of the four, and those follow the health, so it was repeated until nothing moved. A new plan has to be 2% quicker before the four change to it (`Pace.Fitted`), or two that are equally good went round
in circles. If a kit of the four still has to change before launch: copy until nothing moves, then `--rows`, `--write`, and the sum in `HeroTests.RulerIsFrozen`. With `launchedAt` in `power.json` the tool refuses it.

## The ten heroes of the launch (T-134)

The points of `power.json`. Damage and break are counted from the kit; the others are reckoned by hand, in this way:

- **Gauge:** 1 a second for himself is 3 points, for all four 12. A gift of 25 at the start for all is 4.
- **Support:** 1 point for each 1.5% more damage of the team, with the share of the time for which it is there in the real fights of this tool. Half of it when only one element or one kind of damage has it.
- **Survival:** a hero who heals the team as much as an enemy of the usual fight takes from it has 48. Dorrin has 50 for less damage taken by all, his own health and his cover.
- **Price:** Kaeda has to light her state before she has all of it, Veska pays with her own health.

| | Role | Damage | Break | Gauge | Support | Survival | Price | **Sum** | Best | Poor |
|---|---|---|---|---|---|---|---|---|---|---|
| u01 Kaeda | fighter | 70 | 10 | 4 | 12 | 0 | -3 | **93** | long | short |
| u02 Maren | supporter | 33 | 9 | 30 | 16 | 2 | 0 | **90** | long | waves |
| u03 Veska | fighter | 77 | 9 | 8 | 6 | 5 | -9 | **96** | short | long |
| u04 Rusk | breaker | 36 | 33 | 5 | 13 | 3 | 0 | **90** | only while Broken | waves |
| u05 Oriel | healer | 27 | 4 | 15 | 0 | 48 | 0 | **94** | hard hits | waves |
| u07 Dorrin | tank | 27 | 24 | 0 | 2 | 50 | 0 | **103** | no healer | only while Broken |
| u08 Pell | debuffer | 49 | 12 | 12 | 24 | 2 | 0 | **99** | one element | waves |
| u10 Garrick | fighter | 54 | 12 | 5 | 10 | 9 | 0 | **90** | only while Broken | waves |
| u14 Halden | supporter | 38 | 8 | 20 | 22 | 3 | 0 | **91** | one damage type | long |
| u15 Sable | supporter | 50 | 8 | 20 | 8 | 4 | 0 | **90** | waves | no break bar |

The hand columns are an opinion, the fights are not: `HeroTests.TheFirstTen` holds the last two columns against them. Best and poor of the four who are the ruler are seen from the other side: Kaeda is poor in short fights because Veska
in her place needs only 86% of the time.

Three are best in a team and not in a fight. Seconds for each win, whoever stands in the one free place:

| Team | In the free place |
|---|---|
| fire: Kaeda, Maren, ?, Oriel against the usual boss | **Pell 80**, Garrick 88, Rusk 90, Halden 93, Sable 100, Veska 121 |
| magic: Sable, Maren, ?, Oriel against the usual boss | **Halden 78**, Veska 86, Garrick 86, Rusk 93, Pell 109 |
| no healer: Kaeda, Maren, Rusk, ? against the wall | **Dorrin 105 (82% won)**, Halden 123 (43%), Pell 279 (15%), Sable (2%), Garrick (none) |

- **Dorrin makes a team without a healer possible.** Not quicker: against the wall nobody else in Oriel's place wins half of the fights.
- **What the numbers do not show:** `KitWords` of the app cannot say yet "if", "up to", "each second", "at most two layers", a resistance against one kind of damage or a gauge effect with a condition. So no kit has any of it, and
  some are simpler than `docs/tickets/first-ten.md` wants them: Pell and Garrick have no layers, Halden and Sable no conditions. Veska hits no harder the less health she has, and Garrick no harder against a target with wounds.
- **Tamsin (u06)** was not touched and has 73 points. She is number eleven and in no banner.
- **Open, for T-141: in the Arena Sable is too strong and Oriel too weak** since new units give their Arts at once (T-237); before it was Dorrin and Kaeda. Of the fights in which only one side has the hero, at the strength of house team 7, 14 and 21:
  Sable wins 97, 93 and 90%, Oriel 10, 7 and 5%. 20 to 80% is right (`ShippedArenaTests.KnownAsOdd`).

## The damage of level 50 to 90 (`--rows`)

The table of the spec is from before heroes had Super Arts. So these rows are measured: the four, at that level and awakened from 70 on, against the usual boss of the ruler with so much health that
he lasts 90 s. 1,000 fights for each number, seeds from 100,001, 95 of 100 times off by at most 1.2%.

| Level | Before | **Written** | By hand | On auto | Saves for Super Arts |
|---|---|---|---|---|---|
| 50 | 6,190 | **14,900** | 14,779 | 15,097 | not awakened |
| 55 | 6,880 | **15,500** | 15,459 | 15,794 | not awakened |
| 60 | 7,570 | **16,200** | 16,106 | 16,422 | not awakened |
| 65 | 8,460 | **16,800** | 16,717 | 17,045 | not awakened |
| 70 | 9,360 | **21,100** | 21,078 | 21,965 | 26,956 |
| 80 | 11,200 | **22,400** | 22,392 | 23,276 | 28,631 |
| 90 | 13,700 | **23,600** | 23,572 | 24,457 | 30,149 |

**70 to 90 are of 29 December 2026 (T-237), with Arts for a new unit.** While it saved for True Arts they were 26,500, 28,100 and 29,600. Saving is worth a quarter more damage to these four, and harms others: awake Pell won
45% where he won 71% asleep, with the same three at his side (`WakingMakesNobodyWeaker`). So nobody saves until the player says so, and enemies from level 70 on have a fifth less health. The strong giant gets an orb every 2.0 s
instead of 2.3, or a team ten levels lower would win 79%, and 70% is the most.

That the way of measuring is right was seen before the new kits: at 60 and 65 it gave the numbers of the spec within 6%. Now the four do twice as much as the spec counted with, and the enemies have the health for it. Levels 50 and 55 are measured since
T-134, or the enemies would be twice as strong from one chapter to the next. Up to 45 the rows are those of the spec, and `contentBp` makes the difference.

**What does not fit, and no row can cure:**

- **The strong giant is for awakened teams.** Free daily players used to come to it for what awakens their heroes and won 34% by hand. For them there is `fire_giant_first`: the same fight at level 60 for 14 energy, without the Yoke Hammer. By hand 100% and on
  auto 98% with the team of `party.json`; 40 teams of `tools/economy` win 98% of their first visits by hand. Many go on to the strong one before anybody is awakened and win 63% there. It cannot be easier for them: ten levels lower already wins 58% of at most 70%.
- **The ends of chapter 2 and 3 are measured at the levels at which people come** (T-237): 18 and 39, as the robot of T-213 measured, and no longer at the guessed 28 and 50. All 34 first teams, with nothing on but the two items
  of the first session, one level more after every second defeat. This model gives the robot's own fights at 2-10 again, 36 for each level.

  | On auto | First try won | Teams of which half are past it with the 4th try | with the 8th |
  |---|---|---|---|
  | 2-10 before | 23% | 19 of 34 | 23 |
  | 2-10 now | 93% | 34 | 34, and 19 of 20 players of each |
  | 3-10 before | 18% | 13 of 34 | 19 |
  | 3-10 now | 93% | 34 | 34, and 19 of 20 players of each |

  No knight stands before the boss any more, his usual blows take 3% of health and not 8%, and an orb comes every 3.5 s and not 2.5. The big blow still takes 35%. **It is easy now for most:** a team with a healer or a shield nearly always wins
  with the first try, in about 110 s, and that is all right: the hard fights are the giants, the raid and the Arena. The floor against too easy: five levels earlier 34% of the fights are lost at 2-10 and 26% at 3-10, and 20% is the least.
  On the real server the weakest team without a healer (Pell, Garrick, Halden, Sable) got past both in 6 of 6 weeks, with at most 2 tries at 2-10 and 3 at 3-10 (`WithoutAHealer`). The teams lie so far apart that nothing we tried held the weakest under eight tries and the strong ones above one.
- `known-problems.json` is for what the tool itself finds and nobody can repair yet. At the moment it is empty. The tool prints what stands there, and turns red when more comes up or when one is gone.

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

The first of the four that wins at least 70% of 1,000 fights at the level of the stage is the one in `combat.auto.newUnitSlots`: **d**. Until T-134 it was c. With the new kits c needs nearly
twice the target time, because the Arts wait through two waves and the bar of the boss is larger, and the test also wants the time to be right.
Players change it for each unit as before. 2026-12-29, with an awakened team at level 70, the kits of T-134 and the rows of T-237 (before them c won 53% in 177 s), `--settings --fights 200`:

    stage and setting of a new unit                                         wins  real time  lost in wave 1  in wave 2  in wave 3
    fire_giant_advanced, a: everything for the boss only                      0%          -             200          0          0
    fire_giant_advanced, b: skill On, the rest for the boss only              0%          -               0        200          0
    fire_giant_advanced, c: skill and items On, Arts for the boss only       95%      148 s               0          0         10
    fire_giant_advanced, d: everything On                                    99%       70 s               0          0          2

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

A player who keeps his Arts for the boss has everything at once there. So that it still
takes about a minute, the giant hardens its crust: 60% less damage for 11 of every 14 seconds. That is a skill of its own
(`en_fire_giant_crust`), not more health.

## What it does not know

Two ideas of section 21 need an effect with a condition, and the words of the app cannot say one yet (T-166): Kaeda gets stronger the longer the boss is Broken (she has her state instead), and Rusk's break value doubles at 4 orbs (he makes the target take more
break damage instead).
