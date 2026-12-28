## T-185 The power counter counts what the fight does

**User:** A new hero is as strong as the page says, and no kit slips past the check

**Lane:** serial

**Read:** This file, `docs/tickets/T-146*.md`, `docs/POWER_PLAN.md` parts 2 to 5, `tools/validator/README.md`, rulings R39 and R82

**Borrows:** `attackScale` and `attackHalf` of `config/combat.json`, and the sim itself as the yardstick

**Owns:** `tools/validator/PowerCheck.cs`, `tools/validator/PowerCounter.cs`, `tools/validator/PowerLines.cs`, `shared/Game.Config/Power.cs`, `config/power.json`, `config/schemas/power.schema.json`, `shared/Game.Config.Tests/PowerTests.cs`

**Stays out of:** the kits themselves, `sim/`, `server/`, `client/`

**Blocked by:** T-146

**Done when:**
1. An entry in `over` names the row it excuses and excuses only that row: an endless stacking `atk_up` of 50% on u01 is refused → `PowerTests.AnEntryExcusesOneRow`
2. Attack bonuses count along the sim's own curve → `PowerTests.AttackAsInTheFight`
3. A changed kit asks for a new look at the hand-given columns: each line holds a fingerprint of its kit → `PowerTests.AChangedKitIsLookedAtAgain`
4. For each hero of today the counted damage lies near what the sim deals, with the distance allowed written down → `PowerTests.CountedAsFought`
5. `cooldown_cut`, `critical_up` of two passives and of two timed effects count as the fight has them (R39), and what is not counted is named by `--power` → `PowerTests.WhatStacks`
6. `--power` says which file is broken or missing instead of a stack trace, keeps no old reason beside a new value, and `price` has a lower limit → `PowerTests.SaysWhatIsWrong`
7. The breaks that no test noticed in the review of PR 233 have tests: chance of a bonus and of `break_damage`, layers of a passive with a moment, `onlyRace`, `onlyIf`, `artsDamageUpOn`, `criticalDamageUpOnSuper`, the cap of 1,000, rows of a state left out of the kit, least instead of worst value, stacking effects without an amount, `over` older than the hero, `best` of a new line

**Must-hold:** 1, 2, 3, 4

**Notes:** Measured in the review, alone, 3 gauge a second, no orbs or items, counted / fought: u01 68/62, u02 34/39, u04 39/35, u05 26/24, u06 42/50. On u01, `atk_up` 30% counted +20 and brought +9; 100% counted 136 and the sim gave 84. The second reader's hand columns: u02 support 8 instead of 12, u06 support 7 to 8 instead of 10 and `replaces` u02, u05 gauge 15 is the cap, u04 survival 8 is the upper end.
