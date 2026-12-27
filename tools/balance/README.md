# The balance tool

    dotnet run -c Release --project tools/balance/Game.Balance              plays every stage, says what is out of balance
    dotnet run -c Release --project tools/balance/Game.Balance -- config --write    first fills in health, attack and power of the enemies

More: `--fights 200` for a quick look (1,000 without it), `--only raid_dawn` for the stages whose id begins like that, `--settings` for the table of new units below. It is also a step of `scripts/check.sh`. The same config gives the same table on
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
below that 15% at level 1 and an equal step up with each level, the curve of the table. Below level 80 it is not awakened: 100 gauge,
Arts only, two passives. From 80 on it is awakened, with True Arts, Super Arts and 300 gauge, and that is the end of the launch (R79). That it wears three 5-star items at level 70 is a little more than a normal player has.

| Line | Who |
|---|---|
| auto, as a new unit comes | A normal player who never opened the auto settings |
| plays well | By hand, looking three times a second: heals and protects when it is needed, stuns to stop the big attack, breaks |
| 10 levels lower | The first one with a weaker party. It may win at most `limits.lowerWinBp`, or the stage is too easy |
| everything On * | Auto with every slot On. Only to look at |

Nobody has such items in the first levels. `newTeams` in `party.json` play there: at level 1 with nothing on, up to level 15 with one worn item each.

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
Players change it for each unit as before. 2026-12-25, `--settings`:

    stage and setting of a new unit                                      wins  real time  lost in wave 1  in wave 2  in wave 3
    ------------------------------------------------------------------  -----  ---------  --------------  ---------  ---------
    fire_giant_advanced, a: everything for the boss only                   0%          -            1000          0          0
    fire_giant_advanced, b: skill On, the rest for the boss only        37.8%      116 s               0          8        614
    fire_giant_advanced, c: skill and items On, Arts for the boss only  89.2%       84 s               0          0        108
    fire_giant_advanced, d: everything On                               82.2%       75 s               0          0        178

In a and b the items wait for the boss, and with them all the healing. After a change of the fight, look at this table again;
`ANewUnitHasTheFirstSettingThatWins` holds the choice.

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
