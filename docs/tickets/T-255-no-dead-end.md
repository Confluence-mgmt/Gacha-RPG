## T-255 No dead end in the first session

**User:** Wherever a new player stands in the tutorial, something that can be tapped leads on, and one small quiet button in a fixed corner always gets him out

**Lane:** serial

**Read:** `client/Assets/Game/FirstSession/README.md`, `docs/MUST-HOLD.md`, this file

**Borrows:** What is there already: `Patience` of Home (a button that asks again), the page Menu of the fight, `DebugOffer` of the overlay, the walks of `SessionCalls` and `RealServer`

**Owns:** `client/Assets/Game/FirstSession/`, `client/Dotnet/ServerTests/RealDeadEndTests.cs`, `client/Dotnet/Tests/NoDeadEndTests.cs`, `strings/text/first_session.en.json`

**Stays out of:** Home, the quests, the fight's own controls and the server's rules, which other tickets are changing now

**Blocked by:** none

**Done when:**
1. A test walks every state of the first session (every view; slow, no and refused answers, an answer lost after it was done; app put away and brought back, killed and started; battle left and lost; no energy; a pop-up at the wrong moment; an older save; Gifts in the middle; all heroes, no free slot, no books) and is red where nothing leads on -> `NoDeadEndTests`, `RealDeadEndTests`
2. The same for what is drawn: every button that leads on is on the glass, under nothing, at 900x1600, 1080x1920, 1600x900, 1920x1080 and a tablet, and no lesson needs a swipe that a mouse cannot make -> `NoDeadEndTests`
3. Each real dead end is repaired with the known standard fix
4. A small way out stands in one fixed corner in every state: Try again, Start page, and Skip where nothing is lost. What the tutorial gives is never lost and never given twice -> `WayOutTests`
5. Somebody who is stuck today is free with the new build, without Start over -> `NoDeadEndTests`, `RealDeadEndTests`
6. Every page of the first session is among the pictures that Unity makes -> `FirstSessionSceneTests`, category Pictures

**Must-hold:** 1, 3, 4
