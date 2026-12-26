## T-085 What the raid screens still need from the server

**User:** Sees his damage in the raid ranking, and the phone can show the raid fight

**Lane:** serial

**Read:** This file is enough, with `server/README.md` and the README of `WeeklyRaid/` and `Rooms/`. Rulings that apply:

- R59: The raid page of the recording has ranking tabs
- R55, R56: The guild's part, the ranks
- R51: One form for refusals

**Borrows:** What is there: `Rooms/`, `WeeklyRaid/`, `Game.Sim.FromConfig`, the leaderboard of T-062

**Owns:** `server/Game.Server/WeeklyRaid/` `server/Game.Server/Rooms/` `sim/Game.Sim.FromConfig/`, their tests, one migration, `strings/`

**Stays out of:** `config/`, `client/`

**Blocked by:** T-050, T-055, T-059, T-061, T-086

**Done when:**
1. The room adds up the damage of each seat, keeps it with the fighter, and the week keeps the best one → `RaidRankingTests.BestDamage`
2. Ranking of a week by damage and by wins: the first hundred, the own place, friends; no global ids, blocked players and names as everywhere → `RaidRankingTests.Page`
3. `RaidSetup` lives in `Game.Sim.FromConfig`: phone and server build the same fight → `RaidSetupTests.SameHash`
4. A switch for the Weekly Raid alone → `SwitchTests`
5. Texts for the mail reason `WeeklyRaid.Win` and the three refusals → `scripts/check.d` of the strings

**Must-hold:** 1, 3

**Notes:** From T-059: a test that a unit which could not be lent is said in the log (`MatchGroups.LendAsync` throws at the end; without the throw no test is red). From the review of T-084: add the missing tests for selling by itself when the config changes during a fight (`AutoSeller.KindsToSellAsync`: a stage that is of an event in only one of the two configs sells nothing; the main item is read from the config of the fight). Strict review (R11): what players see of others, and the hash. Damage counts from the sim of the server only (law 1, 2). A left or idle seat counts what it did while it was there.
