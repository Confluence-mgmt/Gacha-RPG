## T-134 The kits of the first ten units

**User:** Ten units, each with a job one feels in the first fight

**Lane:** serial

**Read:** This file, `docs/tickets/first-ten.md`, `tools/balance/README.md`, `config/README.md`, spec 6.10, 7.4, 21, rulings R33, R38, R48, R49, R54, R60, R63, R64, R69

**Borrows:** The function of ten kits of the reference game. Never its names, its texts or its wording

**Owns:** `config/units.json`, `config/skills.json`, `config/effects.json`, `config/banners.json`, `config/enemies.json`, `config/arena.json`, `config/words/`, `strings/`, `tools/balance/party.json`, `tools/balance/README.md`

**Stays out of:** `sim/`, `server/`, `client/`

**Blocked by:** T-128, T-129, T-130, T-131, T-132, T-133, T-136, T-140

**Done when:**
1. u01 to u05, u07, u08, u10, u14, u15 are complete, u06 is unchanged; u07, u08, u10 are the starters → `ConfigValidatorTests.ShippedConfigIsValid`
2. All limits of the balance tool hold again, the health of enemies untouched by hand → `scripts/check.sh`
3. Every one of the ten, put in the reference party in place of the unit with the nearest role, wins at least 70% on auto; none makes the fight shorter than 60% of the target → `BalanceTests.EachOfTheTen`
4. The three best generators together stay at 8 gauge a second or less, a new team of three starters reaches 1 → `BalanceTests.GaugeGoals`
5. Every starter with any three of the free draw wins 1-1 to 1-3 → `StoryBalanceTests`
6. The median of an arena fight lies in 40 to 90 s again (R63) → `ArenaCheck`
7. Each True Arts text fits in two lines, and no ability name or sentence equals one of the reference game: checked by a person or reviewer against a list outside the repo → note in the report

**Must-hold:** 1, 2, 5

**Notes:** WAIT (R79): launch has no Ascended tier; this ticket is rewritten when the plan for power over the years stands. Two parts if it grows: first the five in config today, then the five new ones.
