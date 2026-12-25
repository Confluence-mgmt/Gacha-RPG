# The balance tool

    dotnet run -c Release --project tools/balance/Game.Balance              plays every stage, says what is out of balance
    dotnet run -c Release --project tools/balance/Game.Balance -- config --write    first fills in health, attack and power of the enemies

More: `--fights 1000` for a finer table (200 without it). It is also a step of `scripts/check.sh`. The same config gives the same table on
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
Arts only, two passives. From 90 on it is ascended. That it wears three 5-star items at level 70 is a little more than a normal player has.

| Line | Who |
|---|---|
| auto | A normal player: every slot on auto, all the time |
| plays well | By hand, looking three times a second: heals and protects when it is needed, stuns to stop the big attack, breaks |
| settings untouched * | Auto as a new unit comes: everything only for the boss |
| levels lower * | Auto, with a weaker party. If it won as often, the stage would not be hard |

No limit holds for the lines with a star.

## Words in the table

- **Target time**: the seconds of section 6.10, one wave after the other. **Real time**: the average of the fights that were won.
- **gauge/s**: what one living unit gains in a second, from generators, orbs and gifts. Orbs that fall on a full gauge count too.
- **One hit takes**: only hits on units without protection, from an enemy without "attack down". Each unit counts the same.
- **Work**: the dearest tick of all fights, in numbers of the hasher, the unit of `ReplayCostTests`. Counted, not measured: `Work.cs`.

## What it does not know

Two ideas of section 21 need an effect with a condition, and the sim has none: Kaeda gets stronger the longer the boss is Broken (she has a
bonus that grows with each skill instead), and Bram's break value doubles at 4 orbs (he has the highest break value instead).
