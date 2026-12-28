## T-213 A robot plays the first days before a person does

**User:** When I play, nothing is a dead end

**Lane:** serial

**Read:** This file, `tools/roombots/`, `client/Dotnet/`, `docs/tickets/T-189-*.md`

**Borrows:** The pages and logic of the app as they are, the real server with a real database

**Owns:** `client/Dotnet/RealServer/`, `docs/playtest/first-week.md`

**Stays out of:** the stand-in server, any repair larger than a few lines (each find becomes a point of a list for the orchestrator)

**Blocked by:** T-134, T-189, T-210, T-228

**Done when:**
1. The app's own logic plays against the real server from the first start: the first twelve minutes, the first world, every page of the menus once, a pull on each banner, levelling, evolving, equipment, missions, mail, shop with crystals, the Arena, a raid alone, a fight for two, one restart in a fight → one test for each stretch, in the check
2. Every button of every page is pressed at least once with the real server's answers, and none ends in a fault, an empty page or a page one cannot leave → `EveryButtonOnce`
3. The robot plays seven days of the calendar (clock of the test server) and writes down where a new player stands still, runs out of energy, or has nothing to do → `docs/playtest/first-week.md`
4. A list of all finds, worst first, each with the steps

**Must-hold:** 1, 2
