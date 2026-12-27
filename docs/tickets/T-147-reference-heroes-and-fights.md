## T-147 Four reference heroes and eight reference fights

**User:** Old and new heroes stay side by side in the same fights for years

**Lane:** serial

**Read:** This file, rulings R60, R63, R82, `docs/POWER_PLAN.md` parts 3 and 4, `tools/balance/README.md`

**Borrows:** `CarefulPlayer`, `Fight`, `Stage` and the tables of the balance tool

**Owns:** `tools/balance/`, `config/combat.json`, `config/README.md`

**Stays out of:** `sim/`, the kits, enemies of the story

**Blocked by:** T-146, T-156

**Done when:**
1. `--heroes` plays each hero of the config in place of the reference hero of its role in eight fights at level 90 and prints pace, wins, falls, breaks, gauge → `HeroTests.TableOfAll`
2. The four reference heroes are a frozen copy with a date, not the live config: a changed kit does not move the ruler → `HeroTests.RulerIsFrozen`
3. The player of the tool knows when to save gauge: it tries each button, and the pair of buttons, and takes the quickest → `HeroTests.BestButton`
4. The eight fights: usual boss, short, long, waves, without a break bar, only hurt while Broken, hard hits, wall → `HeroTests.EightFights`
5. The rows for level 60 to 90 in `combat.difficulty` are measured with awakened heroes and their Super Arts and written, no longer taken from the spec → `BalanceTests.PaceOfTheAwakened`. Stages of level 70 and up are played with a party awakened at 70 too, as real players do
6. The table is the same on two runs and takes under 10 minutes for 10 heroes; the check runs a small part of it → `HeroTests.SameTwice`

**Must-hold:** 2, 4, 5

**Notes:** In a trial the reference team did about 106,000 damage a second at 90, and the table says 13,700: every boss of level 80 to 90 would fall in seconds. The tool of today plays level 70 with heroes who are not awakened, but a free daily player awakens the first one on day 3. In the trial 96 fights for each line moved the pace by less than 1%. Measured in the review of T-143 with the party awakened at 70 (200 fights): fire_giant_advanced on auto 41 s instead of 83, its boss wave 10 s; h3_10 boss wave 4 s instead of 45, the boss stunned 52 to 61% of the time (limit 40).
