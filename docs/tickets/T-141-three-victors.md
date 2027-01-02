## T-141 The bosses of the first three worlds fight like themselves

**User:** Meets three bosses that each ask something new: break in time, break before the healing, wait for the bark to fall

**Lane:** serial

**Read:** This file, ruling R79 and R80, `docs/CAMPAIGN.md` parts 2 and 4, `config/README.md`, `tools/balance/README.md`

**Borrows:** Mechanics the sim knows today: see part 4 of the campaign; `en_hollow_mountain_crust` for the bark

**Owns:** `config/enemies.json` `config/bosses.json` `config/skills.json` `config/stages.json` and the tests of these files

**Stays out of:** `sim/`, `strings/`, `config/units.json`

**Blocked by:** T-134, T-140, T-156, T-226, T-284

**Done when:**
1. Gorvane slams with his ram, Saint Maelis floats, heals herself and freezes, Harrec grows bark that takes 60% for 11 seconds → `StageTests.ThreeVictors`
2. Races and movement of part 4; bonuses against a race are looked at → `ConfigTests.RacesOfTheWar`
3. The balance tool gives the times of spec 6.10 for all 60 stages with the reference team of the launch era → `tools/balance/REPORT.md`
4. A mid boss at stage 5 of each chapter: the elite, stronger → `StageTests.MidBoss`
5. The report of the economy is written again if a reward or time changed → `tools/economy/REPORT.md`
6. Breaking a boss pays: today a Broken giant takes .5 to .9 times the damage a second, and teams without Orsk never broke a story boss (tester Fights, find 7)

**Must-hold:** 3

**Notes:** The numbers follow the plan for power over the years (R79).

From T-237 (29 December): with Auto on Arts, Sable is too strong and Oriel too weak in the Arena; numbers in the open findings.
