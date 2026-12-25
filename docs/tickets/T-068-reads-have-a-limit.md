## T-068 Limits for reading and for stuck changes

**User:** nothing to see. One player who asks for big lists all day slows nobody down

**Lane:** serial

**Read:** This file, `server/README.md`, `server/Game.Server/Hosting/`. Rulings that apply:

- R11: Strict mode: a reviewer who did not write it. A real Postgres in the tests
- R19: Look the standard way up first and name the source. The built-in answer wins over our own code

**Borrows:** `System.Threading.RateLimiting` (`ConcurrencyLimiter`), part of .NET, as `DatabasePlaces` uses it for changes

**Owns:** `server/Game.Server/Hosting/` `server/Game.Server/Data/` `server/Game.Server.Tests/Hosting/` and the tests of the change handler and the clock

**Stays out of:** the folders of the features

**Blocked by:** T-065

**Done when:**
1. One player has only a few reads running at once; the next ones wait for a moment, then get `too_many_requests` → `ReadLimitTests.OnePlayer`
2. 25 players with full boxes and 200 reads at once do not hold up a bystander: measured in reads that run at once, not in milliseconds → `ReadLimitTests.Bystander`
3. An app that opens a screen with several reads at once never meets the limit → `ReadLimitTests.OpeningAScreen`
4. Changes and reads do not take each other's places → `ReadLimitTests.OwnPlaces`
5. A server with a wrong clock writes one critical line a minute with the number of refused calls, not one for each call → `ClockTests.OneLineAMinute`
6. A whole change has an end: a deadline of the server, never tied to the call. A change stuck in our own code gives back its connection, its place and the player → `ChangeDeadlineTests`
7. The clock limit cannot be set so low that a slow answer of the database looks like a wrong clock → `ClockTests.LeastLimit`
8. A login that nobody waits for any more ends its wait, and a test holds it → `HangUpTests.DeadLogins`

**Must-hold:** 2, 3

**Notes:** Found by the attack review of T-045: 200 calls at once of the unit screen with 1,000 items raised the answer time of a bystander from 27 to about 750 ms on the busy test machine; `GetBox` on main has no limit either. The numbers are settings of the server, checked at the start.

Points 5 to 8 come from the review of T-065 (PR 51): `ChangeHandler.cs:112` and `:123`. `HangingUpWhileWaiting` was red once in about 390 cases and nobody knows why: look for it. The `WaitedTooLong` cases need a change to start within 3 s, make that safe on a slow machine.
