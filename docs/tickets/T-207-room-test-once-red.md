## T-207 Two players fight together, and the test is sure of it

**User:** A fight together starts for both, every time

**Lane:** parallel

**Read:** This file, `docs/tickets/T-082*.md`, `docs/tickets/T-088*.md`, `docs/tickets/T-191*.md`

**Borrows:** The room of T-050 and its real-server tests

**Owns:** `client/Dotnet/ServerTests/RealRoomTests.cs`, `client/Assets/Game/RoomScreens/`

**Stays out of:** the rules of the fight, the limits of the rooms

**Blocked by:** T-191

**Done when:**
1. The cause is named with proof: `RealRoomTests.TwoPlayersFightTogether` failed once on GitHub (job 161872331616, commit 216b13fb) with "Nullable object must have a value" → the report
2. If the app or the server is at fault, a test brings the fault every time before the repair and never after it → `RealRoomTests`
3. If the test is at fault, it waits for the event it needs, never for a time; it is not weakened, skipped or repeated until green
4. 200 runs side by side with other work stay green

**Must-hold:** 1

**Notes:** "Running it again is not a fix" (AGENTS.md).
