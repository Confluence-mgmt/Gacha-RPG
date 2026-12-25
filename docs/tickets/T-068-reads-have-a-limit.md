## T-068 Reading has a limit for each player

**User:** nothing to see. One player who asks for big lists all day slows nobody down

**Lane:** serial

**Read:** This file, `server/README.md`, `server/Game.Server/Hosting/`. Rulings that apply:

- R11: Strict mode: a reviewer who did not write it. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** `System.Threading.RateLimiting` (`ConcurrencyLimiter`), part of .NET, as `DatabasePlaces` uses it for changes

**Owns:** `server/Game.Server/Hosting/` `server/Game.Server.Tests/Hosting/`

**Stays out of:** the folders of the features

**Blocked by:** T-045, T-065

**Done when:**
1. One player has only a few reads running at once; the next ones wait for a moment, then get `too_many_requests` → `ReadLimitTests.OnePlayer`
2. 25 players with full boxes and 200 reads at once do not hold up a bystander: measured in reads that run at once, not in milliseconds → `ReadLimitTests.Bystander`
3. An app that opens a screen with several reads at once never meets the limit → `ReadLimitTests.OpeningAScreen`
4. Changes and reads do not take each other's places → `ReadLimitTests.OwnPlaces`

**Must-hold:** 2, 3

**Notes:** Found by the attack review of T-045: 200 calls at once of the unit screen with 1,000 items raised the answer time of a bystander from 27 to about 750 ms on the busy test machine; `GetBox` on main has no limit either. The numbers are settings of the server, checked at the start.
