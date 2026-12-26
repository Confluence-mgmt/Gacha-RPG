## T-077 Menu frame and Home

**User:** Is at home in one glance and one tap from everything

**Lane:** serial

**Read:** This file, `docs/REFERENCE_TOUR.md` (the measures) and the recording it names, at the seconds of these screens. Spec 5, 11.1, 11.2 and 14. Rulings that apply:

- R59: The build of every screen follows the recording one to one, the pictures are ours
- R58: One plain look now. The look itself comes in T-076
- R28, R30: Look, never copy. The reference stays outside the repo
- R8: Client logic is plain C# compiled and tested by `dotnet` too. Unity runs after the merge

**Borrows:** Parts and tokens of T-040, the net code of T-007

**Owns:** `client/Assets/Game/Menu/` `client/Assets/Game/Home/` `client/Assets/Game/App/` `client/Assets/Game/Boot/` `client/Assets/Game/Net/Tests/`

**Stays out of:** `client/Assets/Game/BattleView/`, `client/Assets/Game/BattleOverlay/`, `server/`

**Blocked by:** T-007, T-040

**Done when:**
1. Top bar, title plate, Back, main button, six tabs, pop-ups and the quest bar exist once, and every menu screen stands in them → `MenuFrameTests.OneFrame`
2. Places and sizes of the frame and of Home as in the table, give or take 8, on small phone, tall phone and tablet → `ScreenshotTests.Home`
3. A tap answers within one picture. Page change, rows, fade and flying rewards take the times of the table, and the player can act before they end → `MenuMotionTests.Times`
4. Six tabs from everywhere, Back goes one step, a list keeps its place, a second tap opens nothing twice → `MenuWayTests.TabsAndBack`
5. Rank, gold, crystals and energy run up and count down with the clock of the server → `TopBarTests.FollowsTheServer`
6. The figure of the first team member stands behind Home, changes, and shows its values at a tap → `HomeTests.Figure`
7. Gifts, news, items and missions: read, use, claim, claim all, GO! leads to the place → `HomeTests.GiftsAndMissions`
8. Captures of all these, each beside its second of the recording, outside the repo: every part has its partner in the same place, and no picture, frame or word is theirs → `client/Assets/Game/Home/README.md`
9. Five screen tickets can work side by side without a shared file (found by T-010): texts may lie in one file for each feature, loaded and checked together, a word twice is an error; one stand-in server for tests that a feature adds its calls to; "signed in" and the reader for packed files are asked in one public place, not in Boot → `SideBySideTests`

**Must-hold:** none

**Notes:** Later screens register here: one line each, no change to this folder. News need a source: until the server has one, no button. Everything of value is decided by the server; the screen asks and shows (law 1). Words only from `/strings`. A feature that is switched off or not unlocked says so in the words of the server. A thing of the recording that we do not have gets no button, its place stays free. Also touched, with leave: `shared/Game.Strings/`, `shared/Game.Strings.Tests/`, `strings/`, `client/Assets/Game/UiKit/`, `client/Assets/Game/BuildInfo/`, `client/README.md`, `client/Dotnet/Tests/Boot/PhoneStorageTests.cs`.
