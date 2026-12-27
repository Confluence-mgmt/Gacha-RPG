# The page that watches strength

Built by T-148. One page `/Power` for the admin side, read once a month, ten measures. It only tells; people decide (`POWER_PLAN.md` part 10). **Sums only: no line names a player**, nothing is compared across other apps (spec 19.4, law on personal data).

## The ten measures

Compared with the same week a quarter before. Under 500 fights: grey, "too few". About 2,400 fights for each group make 2 points sure.

| # | Measure | Yellow | Red |
|---|---|---|---|
| 1 | Time to win: teams whose youngest hero is over 12 months, against teams with one under 3 months | 15% slower | 25% slower |
| 2 | Wins in the hardest open fight, whole game | 5 points down | 10 points down |
| 3 | Hard fights won with 2 or more heroes over 12 months, of all won | under 50% | under 35% |
| 4 | Use of one hero among those who own it, at the cap | over 50% | over 70%, or over 40% in **every** kind of fight |
| 5 | Launch heroes that stand in one of the ten most used teams | under 70% | under 50% |
| 6 | Best against weakest hero of a role, time to win | 1.3 times | 1.5 times |
| 7 | Quickest 1% of wins, the same fight as last quarter | 5% quicker | 10% quicker |
| 8 | Share of a new hero in the income of its 8 weeks | 50% | 70% |
| 9 | Players who come back after 30 days and did not get the new hero, against those who did | 3 points more loss than usual | 6 points |
| 10 | Letters and reviews with words like "useless now", "power creep" | twice the usual | 4 times |

3, 5 and 9 mean something from month 12 on. Until then the page shows "too young". 8 needs the shop (T-112).
**Beside the ten, once a week:** the ten heroes that stand out most from their budget, with best and poor kind of fight as planned and as real.

## What the server has to write down, from day one

| Event | Today | Missing |
|---|---|---|
| Fight: stage, config, seed, team, won or lost, ticks, auto | `battles`, kept at least 7 days, then deleted | a daily sum that stays |
| Team in it: hero, tier, stats, items | yes | level, breaks, level of each item |
| Share of damage, break, healing, gauge for each hero; who fell and when | no | comes from the replay on the server, which checks the fight anyway |
| Raids with four, weekly raid | `room_fights`, `weekly_raid_fights`, deleted | the same daily sum |
| Arena | `arena_fights` | the same, attack and defense apart |
| Who owns which hero, how far grown | `units`, only as it is now | one count each night: owned, awakened, at the cap, fully awakened |
| Age of a hero | no | `releasedAt` in `power.json` |
| Summons by hero | `pulls`, `daily_numbers` | nothing |
| Income by banner | when the shop is open | a sum by banner and week |
| Coming back after 1, 7, 30 days | `daily_numbers` | the same for "got the new hero" and "did not", from 200 players each on |
| **The gate of Ascended** | no | share of players over 90 days who own four fully awakened heroes; share who own one of the first group |

**The one table that stays** (`power_daily`): day, config version, kind of fight, stage, hero, role, era, age class (under 3, 3 to 12, over 12 months), place in the team count, fights, wins, sum of ticks, falls, shares of damage, break, healing, gauge. About ten heroes x 60 stages x 3 is under 2,000 lines a day. Quickest 1%: ten steps of time for each stage and day, not single fights.
**Not written:** ids of players or devices, names, countries, money of single players. Groups under 200 players are shown as "too few".

## The page

```
STRENGTH            November 2027        config 2027-11-02      48,210 hard fights
  1  Old teams against new, time to win        +9%    last month +8%      green
  2  Wins in the hardest fight                 61%    -3 points           green
  4  Most used hero (among owners)             Maren 57%                  YELLOW
  6  Best against weakest, by role             support 1.4                YELLOW
  ...
THE TEN THAT STAND OUT          points  use   best: planned / real     poor: planned / real
  Maren Sol                      99     57%   long / long              short / short
  Pell Quickwick                100      9%   one element / none       waves / waves
GATE OF ASCENDED        four fully awakened: 41% (needs 50%)     one of the first group: 88% (needs 70%)
NEXT                    raise: Pell, 1 December (public)         decided by: __   second reader: __
```

(Numbers in the picture are invented.) No graph, no script, as the page Numbers. A red line also writes one note on the start page of the admin side.

## Once a month, 30 minutes

1. Look at the ten. All green: nothing is done, and that is written down.
2. Red or twice yellow: play the fight with the balance tool and the frozen ruler. Does the tool see it too? Then it is the kit. If not, it is a team or a trick: look for that.
3. Choose from the table in part 10 of the plan. Default is raising others.
4. One decides, a second one signs, the calendar shows it.

Before a new hero goes out: the same table from the tool alone. Four and twelve weeks after: planned against real. If the tool is off by more than 10% twice, the tool is repaired before the next hero.
