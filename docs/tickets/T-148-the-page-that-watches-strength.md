## T-148 The page that watches strength

**User:** Somebody notices when a hero is much too strong or old heroes are left behind, before the players have to say it

**Lane:** serial

**Read:** This file, rulings R46, R82, `docs/POWER_DASHBOARD.md`, spec 17.4 and 19.4, `server/Game.Server/Admin/README.md`

**Borrows:** `daily_numbers` with `By`, `NumbersJob`, the page Numbers, the replay of the fights that the server checks anyway

**Owns:** `server/Game.Server/Admin/Pages/Power.cshtml`, `server/Game.Server/Admin/Pages/Power.cshtml.cs`, `server/Game.Server/Admin/NumbersJob.cs`, `server/Game.Server/Admin/Pages/_Layout.cshtml`, `server/Game.Server/Power/`, `server/Game.Server/Battles/`, `server/Game.Server/Migrations/0030_power.sql`, `server/Game.Server/Privacy/TablesBefore.cs` and the tests of these

**Stays out of:** `client/`, `config/`, all other features of the server

**Blocked by:** T-074, T-116, T-143, T-146, T-193

**Done when:**
1. Each finished fight adds to sums by day, stage, hero, era, age class, won or lost: time, falls, share of damage, break, healing, gauge. No line names a player → `PowerSumsTests.NoPlayer`
2. The team kept with a fight has level, breaks and item levels too → `BattleTeamTests.WholeTeam`
3. Shares of a hero come from the replay on the server, never from the phone → `PowerSumsTests.FromTheReplay`
4. The nightly job works out the ten measures of the dashboard; under 500 fights it says "too few", not a color → `PowerNumbersTests.TooFew`
5. The page `/Power`: ten lines with value, last month, green, yellow, red, and the ten heroes with the largest difference → `PowerPageTests.OnePage`
6. A red measure writes one line into the notes of the admin side and changes nothing in the game → `PowerNumbersTests.OnlyTells`
7. Deleting a player leaves the sums as they are, because nothing in them points to anybody → `PrivacyTests.PowerSums`

**Must-hold:** 1, 3, 4

**Notes:** If two migrations are ready at once, the later one takes the next number. Extra server time of the replay: measure it, the limit is 5% of a check.
