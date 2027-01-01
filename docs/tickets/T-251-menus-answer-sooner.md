## T-251 Menus answer sooner and move in one piece

**User:** A page is there sooner, comes in once, and goes the way I swipe

**Lane:** serial

**Read:** This file, `docs/tickets/round-2-feel.md` (the finds named below, with file, line and numbers), `docs/POLISH_GUIDE.md`, `docs/REFERENCE_TOUR.md`, R59, R85, R87, R107, R110

**Borrows:** The movements the kit and the fight already have

**Owns:** `client/Assets/Game/UiKit/Logic/Motion.cs`, `client/Assets/Game/Menu/Logic/MenuDesk.cs`, `client/Assets/Game/Menu/Logic/Layer.cs`, `client/Assets/Game/Menu/Logic/TopBar.cs`

**Stays out of:** any purchase, colors and sizes (T-250), what pages say

**Blocked by:** none

**Done when:**
1. A page asks the server at the tap, not after the slide; a tap on Back during the slide drops the answer, and nothing is asked twice -> `MenuDeskTests.AsksAtTheTap`, `MenuDeskTests.BackDropsTheAnswer` (find 2)
2. A list comes in once: grey rows only after .3 s without an answer, real rows take their place without a slide -> `LayerTests.OneEntry` (find 3)
3. Tabs and swipes: the old part leaves, the new one comes, in the direction of the swipe -> `LayerTests.GoesWithTheSwipe` (find 6)
4. A pressed button darkens at once -> `MotionTests.DarkAtOnce` (find 8); bars of energy and rank run like their numbers (find 12); grids come as one block (find 16)
5. No page waits longer than before, and the calm setting still switches movement off

**Must-hold:** 1, 2

**Notes:** Round 2 of the test team, 1 January 2027. Our side was read from the code, not seen moving: prove each find before repairing it.
