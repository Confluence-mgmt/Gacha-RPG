## T-236 Two tests that fail by themselves

**User:** Repairs reach me without waiting for luck

**Lane:** serial

**Read:** This file, `docs/LESSONS.md`

**Borrows:** The tests as they are

**Owns:** `server/Game.Server.Tests/Data/ChangeDeadlineTests.cs`, `client/Assets/Game/BattleOverlay/Tests/Logic/ChainTests.cs`

**Stays out of:** the limits: none gets looser, none is skipped, nothing runs twice

**Blocked by:** none

**Done when:**
1. The cause of the red `AStuckChangeGivesEverythingBack` (TriesAgainForEver, hungUp False) is shown, not guessed: a read timeout after 48 s on commit 7493cb02; the reviewer suspects its own four loops that try again without a pause -> the test holds on one slow core, 50 times in a row
2. The cause of the red `ItLeavesNoGarbage` is shown: 34 bytes for each picture instead of under 8 on commit 79e99e9c -> it measures only what the display itself leaves, also while other tests run beside it
3. The cause of the server part 6 that said nothing for 15 minutes and was stopped (run of c34b89b7 on 29 December, a change of the client only) is shown -> no server test can hang without saying its name: a limit for each test, or the last test's name in the log

**Must-hold:** 1, 2, 3

**Notes:** If one of them turns out to be a fault of the game and not of the test, that is repaired.
