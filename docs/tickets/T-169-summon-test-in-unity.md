## T-169 The summon runs from the tab to the result in Unity

**User:** I pull, the portal opens, and after the reveal I see my result

**Lane:** serial

**Read:** `docs/HANDOFF.md`, part 4; `client/Assets/Game/SummonScreens/README.md`; the log of the Unity run 52129455632

**Borrows:** Our own scene tests and the way T-167 found the race in the Impact test

**Owns:** `client/Assets/Game/SummonScreens/`

**Stays out of:** the look of the portal (R90), prices and chances, the server

**Blocked by:** T-167

**Done when:**
1. The cause is known and named in the report: `SummonSceneTests.FromTheTabToTheResult` ends in Unity with "20 seconds: after Open" while the parts called `Before/…` still stand, in two runs one after the other
2. If the app itself stands still, a player gets on in the same case → `SummonSceneTests.FromTheTabToTheResult`
3. If only the test is wrong, it waits for what a player sees, with no longer time limit → `SummonSceneTests.FromTheTabToTheResult`
4. The next Unity run on main is green, all pictures without faults

**Must-hold:** 2, 3

**Notes:** The test waits after "Open" for an object called "Portal sound" (`SummonSceneTests.cs:74`, made in `PortalSound.cs:17`, both new with T-136). Find out whether it is ever made on a machine without sound, or is gone before the test looks. `AUnitWithArtPlaysItsOwnMoves` passes in the same runs. Suspects: the portal (T-136) or the loading of the five paintings, which are not compressed. Two tries, then the orchestrator looks.

**Seen on 27 December in run 52159648575 (commit 6528a0f1):** when the test gives up, the result stands there: `Head=What came | Card/1 | Name/1=Maren Sol | Close=OK`. So the player does get to the result; the object "Portal sound" was never seen, or was gone too soon. `PortalSound.Play` makes no object when the volume of effects is 0 (`PortalSound.cs:14`): look whether an earlier test leaves that setting behind, and whether the reveal is skipped by the second tap of `Go`. All 99 pictures of that run have no fault. The other red test, `ImpactSceneTests.WhenItCannotStartTheFightGoesOn`, is cured by T-167.
