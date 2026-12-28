## T-146 The power budget is a file and a check

**User:** A new hero is new, and does not make the heroes one owns worthless

**Lane:** serial

**Read:** This file, ruling R82, `docs/POWER_PLAN.md` parts 2 to 5, `docs/tickets/first-ten.md`, `tools/validator/README.md`

**Borrows:** The way the validator reads all files and names the place of a fault

**Owns:** `config/power.json`, `config/schemas/power.schema.json`, `config/README.md`, `shared/Game.Config/Power.cs`, `shared/Game.Config/ConfigLoader.cs`, `tools/validator/`

**Stays out of:** the kits themselves, `sim/`, `server/`, `client/`

**Blocked by:** T-144

**Done when:**
1. `power.json` holds the limits of the plan (total, each column by role, effects per button and kit, the top of each span at launch, the year line) and one line per hero: points in six columns, `releaseEra`, `budgetVersion`, `releasedAt`, `best`, `poor`, `raisedAt`, `replaces` → `ConfigValidatorTests.PowerFile`
2. Damage and break points are worked out from the kit; a typed number that differs is refused → `PowerTests.CountedNotTyped`
3. A hero over the total or a column, or with 15 effects at launch, turns the check red with hero, column and number → `PowerTests.OverTheLimit`
4. Two heroes of one role with the same `best` in the same year are refused → `PowerTests.NoTwins`
5. A generator of the kind `independent` may stand only on a passive or needs a highest number of layers → `PowerTests.NoEndlessGauge`
6. A value above the launch line of its span needs an entry with era and reason → `PowerTests.TopOfTheSpanIsKept`
7. The section "Before the first kit uses the new words" of `docs/handoff/followups.md`: each line repaired with a test that was red first, or already done by T-129 to T-133 and T-176, or named with the reason → `LinkCheckTests`, `BalanceTests`

**Must-hold:** 2, 3, 5

**Notes:** 5 was found by measuring: a True Arts that gave 2 gauge a second for 100 seconds, `independent`, added up with itself and gave its hero more than 20 a second in a three-minute fight.
