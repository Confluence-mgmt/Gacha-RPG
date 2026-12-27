## T-088 Raids hold on a bad mobile line

**User:** A tunnel or a weak signal does not throw me out of the raid

**Lane:** parallel

**Read:** This file, `docs/GACHA_RPG_SPEC.md` 13.4, `server/Game.Server/Rooms/README.md`, `docs/tickets/T-051-*.md` (its last section)

**Borrows:** What known network makers use as their limit for a silent phone: look it up at the source, for at least two of them, and write the numbers with the link into the README

**Owns:** `server/Game.Server/Rooms/RoomHub.cs` `server/Game.Server/Rooms/RoomSettings.cs` `server/Game.Server/Rooms/RoomsFeature.cs` `server/Game.Server/Matching/MatchHub.cs` and their tests `tools/roombots/` (allowed by the orchestrator during the work: its judge called every takeover a fault), and what listening needs in `Rooms/` and `Matching/` (also allowed)

**Stays out of:** `client/`

**Blocked by:** T-051, T-085, T-086

**Done when:**
1. Two limits instead of one: auto takes over 3 s after the last sign of life, as today; the connection itself is ended only after a longer silence (about 10 s, see Borrows) → `BadLineTests.FiveSecondsOfSilenceKeepTheConnection`, red before
2. Any answer or call of the phone is a sign of life, not only the answer to the newest heartbeat; a steady round trip of 1.5 s is never cut → a test with a slowed line, red before
3. A phone that is really gone still frees its seat, its room and its memory in the time the README names → the tests of today
4. The bots of T-051 with 4 to 5 % loss: broken connections before and after, both numbers in the README
5. `FlowTests.StepAllocatesNothing` was red once (544 bytes), without a cause in the sim: measure three fresh battles and ask for 0 in the best. A real allocation comes in all three → a sim that allocates on purpose turns it red
6. `ReplayCostTests.UnderBudget` does not depend on how busy the machine is → the same way or processor time, and a slowed replay turns it red

**Must-hold:** 1

**Notes:** Also touched, with leave: `FlowTests` and `ReplayCostTests` in the tests of the sim. Found by the builder and the reviewer of T-051. MagicOnion 7.12.0 (`StreamingHubHeartbeatManager`) runs its 2 s from the first beat without an answer, and only the answer to the newest beat counts. Each cut costs a new connection and the whole log again, so many at once feed themselves. Strict review (R11).
