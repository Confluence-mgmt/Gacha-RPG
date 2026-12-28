## T-176 No hero can break the game by a line in the config

**User:** No hero wins alone because of a slip in a table

**Lane:** serial

**Read:** `docs/handoff/followups.md` (first part), `docs/tickets/T-128-*.md`, `docs/tickets/T-131-*.md`, `tools/validator/README.md`, rulings R51, R53

**Borrows:** `LinkCheck` and `EconomyCheck` of the validator

**Owns:** `tools/validator/` `shared/Game.Config.Tests/` `config/schema/`

**Stays out of:** the numbers of today's heroes, `sim/` except one line named below, `client/`, `server/`

**Blocked by:** T-131, T-132

**Done when:**
1. A `cooldown_cut` that is not clearly smaller than the cooldown it can reach, counted for a whole team, is refused with its own words → `LinkCheckTests.CooldownCutHasALimit`
2. An effect on a side where it means nothing (`break_damage_taken_up` on heroes, `break_damage_up` and `healing_up` on enemies, `break_damage` of an enemy on heroes) is refused → `LinkCheckTests.TheWrongSide`
3. A `heal` without a length on a passive is checked as what it is, paid every second, and the README says so → `LinkCheckTests.HealThatNeverEnds`
4. `break_damage`, `break_bar_cut` and `StatSheet` in the hash each have a test that goes red when the line is taken out → named in the pull request
5. The config of today passes unchanged and its fights keep their hash → `BattleTests`

**Must-hold:** 3

**Notes:** Must be on main before T-134 writes the first kits. Absurd numbers that would overflow `BreakModule.cs:75` get a limit in the schema.
