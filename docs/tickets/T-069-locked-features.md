## T-069 Features that are not unlocked refuse

**User:** New things open one after the other, and nothing works before its time

**Lane:** serial

**Read:** This file, `server/README.md`, `server/Game.Server/Progress/README.md` ("One line for each feature"). Rulings that apply:

- R11: Strict mode: a reviewer who did not write it. A real Postgres in the tests
- R51: One form for refusals and previews

**Borrows:** `IPlayerUnlocks` from T-058

**Owns:** the one line and its test in each of these folders: `server/Game.Server/Daily/` `server/Game.Server/Growth/` `server/Game.Server/Equipment/` `server/Game.Server/Shops/` `server/Game.Server/Social/` `server/Game.Server/Rooms/` `server/Game.Server/Arena/`

**Stays out of:** `config/`, `sim/`, `client/`, the rules of the features

**Blocked by:** T-050, T-055, T-056, T-057, T-058, T-067, T-075, T-085, T-087, T-088, T-143

**Done when:**
1. Every row of the table "One line for each feature" is in the code → `UnlockTests.EveryFeature`, one case for each feature: locked is refused with the reason and nothing changed, unlocked works
2. A preview says the same as the change → `UnlockTests.PreviewsSayTheSame`
3. What a player has already is never lost by a lock: claims from the mail, rewards already earned, a unit that is already awakened → `UnlockTests.NothingIsTakenAway`
4. The stage that friends ask for is the one of the unlock table; the server refuses a config where they differ → `UnlockTests.OneTable`
5. An unlock that an awakening, a rank up or a level reached is written down before the unit can be gone → `UnlockTests.Settled`
6. A test goes red when a value is added to `Feature` and nobody asks for it → `UnlockTests.NobodyForgotten`

**From T-058 (story):** the line for each feature is in `server/Game.Server/Progress/README.md`. Call `SettleAsync` after a rank up and at the end of Growth's `StepAsync`. The stage that opens friends must be the one of `Feature.Friends`. An unknown pull tier in a saved draw still throws on an older server: make it `try_again`.

**Must-hold:** 1, 3

**Notes:** Made from the report of T-058 (PR 55). The Weekly Raid (T-061) brings its own line. From T-143: the closed line `ascension` gets the common answer for locked features here too, then `UnlockTests.AscensionIsClosed` follows.
